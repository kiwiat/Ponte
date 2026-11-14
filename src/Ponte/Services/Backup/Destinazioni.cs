using System.Diagnostics;
using System.Text.Json;

namespace Ponte.Services;

/// <summary>
/// Dove vanno le copie dei backup fuori da questo computer.
/// </summary>
public interface IDestinazioneBackup
{
    /// <summary>Per l'interfaccia: "Google Drive per desktop", "rclone · gdrive:PonteBackup"…</summary>
    string Descrizione { get; }

    /// <summary>Percorso o indirizzo completo.</summary>
    string Indirizzo { get; }

    /// <summary>Errore se la destinazione ora non si può usare (disco scollegato, rclone senza rete…), null se va.</summary>
    Task<string?> ControllaAsync(CancellationToken ct);

    Task<List<FileBackup>> ElencaAsync(CancellationToken ct);
    Task CaricaAsync(string fileLocale, string nome, CancellationToken ct);
    Task<string?> LeggiTestoAsync(string nome, CancellationToken ct);
    Task ScaricaAsync(string nome, string fileLocale, CancellationToken ct);
    Task EliminaAsync(string nome, CancellationToken ct);
}

/// <summary>
/// Una cartella del computer: Google Drive per desktop, la cartella sincronizzata da rclone, iCloud, un disco esterno…
/// Ogni file prende il nome definitivo solo quando la copia è completa (.partial prima), come in LifeCore.
/// </summary>
public class CartellaDestinazione(string cartella, string descrizione, bool creaSeManca = true) : IDestinazioneBackup
{
    public string Descrizione => descrizione;
    public string Indirizzo => cartella;

    public Task<string?> ControllaAsync(CancellationToken ct)
    {
        try
        {
            if (!Directory.Exists(cartella))
            {
                var padre = Path.GetDirectoryName(cartella);
                if (!creaSeManca || padre is null || !Directory.Exists(padre))
                    return Task.FromResult<string?>($"La cartella {cartella} non c'è (disco scollegato o cartella spostata?).");
                Directory.CreateDirectory(cartella);
            }
            var prova = Path.Combine(cartella, $".ponte-prova-{Guid.NewGuid():N}");
            File.WriteAllText(prova, "ok");
            File.Delete(prova);
            return Task.FromResult<string?>(null);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return Task.FromResult<string?>($"Non riesco a scrivere in {cartella}: {e.Message}");
        }
    }

    public Task<List<FileBackup>> ElencaAsync(CancellationToken ct) => Task.FromResult(
        !Directory.Exists(cartella)
            ? []
            : new DirectoryInfo(cartella).GetFiles("ponte_*.db")
                .Select(f => NomiBackup.Leggi(f.Name, f.Length))
                .OfType<FileBackup>()
                .OrderByDescending(f => f.Data)
                .ToList());

    public Task CaricaAsync(string fileLocale, string nome, CancellationToken ct)
    {
        Directory.CreateDirectory(cartella);
        var destinazione = Path.Combine(cartella, nome);
        var parziale = destinazione + ".partial";
        File.Copy(fileLocale, parziale, overwrite: true);
        File.Move(parziale, destinazione, overwrite: true);
        return Task.CompletedTask;
    }

    public async Task<string?> LeggiTestoAsync(string nome, CancellationToken ct)
    {
        var percorso = Path.Combine(cartella, nome);
        return File.Exists(percorso) ? await File.ReadAllTextAsync(percorso, ct) : null;
    }

    public Task ScaricaAsync(string nome, string fileLocale, CancellationToken ct)
    {
        File.Copy(Path.Combine(cartella, nome), fileLocale, overwrite: true);
        return Task.CompletedTask;
    }

    public Task EliminaAsync(string nome, CancellationToken ct)
    {
        File.Delete(Path.Combine(cartella, nome));
        return Task.CompletedTask;
    }
}

/// <summary>
/// rclone usato direttamente (soprattutto su Linux): copia i backup su un remote, es. gdrive:PonteBackup.
/// Non servono cartelle sincronizzate né timer: basta un remote configurato con "rclone config".
/// </summary>
public class RcloneDestinazione(Rclone rclone, string remote, string cartella = Percorsi.NomeCartellaCloud) : IDestinazioneBackup
{
    private string Base => $"{remote.TrimEnd(':')}:{cartella}";

    public string Descrizione => $"rclone · {Base}";
    public string Indirizzo => Base;

    public async Task<string?> ControllaAsync(CancellationToken ct)
    {
        var (codice, _, errore) = await rclone.EseguiAsync(["lsf", "--max-depth", "1", $"{remote.TrimEnd(':')}:"], ct, TimeSpan.FromSeconds(30));
        return codice == 0 ? null : $"rclone non riesce a raggiungere {remote}: {Ultima(errore)}";
    }

    public async Task<List<FileBackup>> ElencaAsync(CancellationToken ct)
    {
        var (codice, uscita, errore) = await rclone.EseguiAsync(["lsjson", "--files-only", Base], ct);
        if (codice != 0)
        {
            // La cartella non esiste ancora: nessun backup.
            if (errore.Contains("directory not found", StringComparison.OrdinalIgnoreCase)) return [];
            throw new IOException($"rclone lsjson: {Ultima(errore)}");
        }
        return LeggiElenco(uscita);
    }

    /// <summary>Legge l'uscita di "rclone lsjson".</summary>
    public static List<FileBackup> LeggiElenco(string json)
    {
        using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "[]" : json);
        return doc.RootElement.EnumerateArray()
            .Select(e => NomiBackup.Leggi(e.GetProperty("Name").GetString() ?? "", e.TryGetProperty("Size", out var s) ? s.GetInt64() : 0))
            .OfType<FileBackup>()
            .OrderByDescending(f => f.Data)
            .ToList();
    }

    public async Task CaricaAsync(string fileLocale, string nome, CancellationToken ct) =>
        await Controlla(await rclone.EseguiAsync(["copyto", fileLocale, $"{Base}/{nome}"], ct), "copyto");

    public async Task<string?> LeggiTestoAsync(string nome, CancellationToken ct)
    {
        var (codice, uscita, _) = await rclone.EseguiAsync(["cat", $"{Base}/{nome}"], ct);
        return codice == 0 ? uscita : null;
    }

    public async Task ScaricaAsync(string nome, string fileLocale, CancellationToken ct) =>
        await Controlla(await rclone.EseguiAsync(["copyto", $"{Base}/{nome}", fileLocale], ct), "copyto");

    public async Task EliminaAsync(string nome, CancellationToken ct) =>
        await Controlla(await rclone.EseguiAsync(["deletefile", $"{Base}/{nome}"], ct), "deletefile");

    private static Task Controlla((int Codice, string Uscita, string Errore) esito, string comando) =>
        esito.Codice == 0 ? Task.CompletedTask : throw new IOException($"rclone {comando}: {Ultima(esito.Errore)}");

    private static string Ultima(string errore) =>
        errore.Split('\n', StringSplitOptions.RemoveEmptyEntries).LastOrDefault()?.Trim() ?? "errore sconosciuto";
}

/// <summary>Un remote configurato in rclone ("gdrive", tipo "drive").</summary>
public record RemoteRclone(string Nome, string Tipo)
{
    public bool GoogleDrive => Tipo == "drive";
}

/// <summary>
/// Il programma rclone, se c'è. Lo cerca nel PATH e nei posti soliti: un'app avviata dal Finder non ha il PATH del terminale.
/// </summary>
public class Rclone
{
    private static readonly string[] CartelleSolite =
    [
        "/opt/homebrew/bin", "/usr/local/bin", "/usr/bin", "/bin", "/snap/bin",
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "bin"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "bin"),
    ];

    private readonly Lazy<string?> percorso = new(() => Trova());

    public string? Percorso => percorso.Value;
    public bool Installato => Percorso is not null;

    private static string? Trova()
    {
        var nome = OperatingSystem.IsWindows() ? "rclone.exe" : "rclone";
        var cartelle = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator).Concat(CartelleSolite);
        return cartelle.Where(c => c.Length > 0).Select(c => Path.Combine(c, nome)).FirstOrDefault(File.Exists);
    }

    public virtual async Task<(int Codice, string Uscita, string Errore)> EseguiAsync(
        string[] argomenti, CancellationToken ct, TimeSpan? limite = null)
    {
        if (Percorso is null) return (-1, "", "rclone non è installato");

        var avvio = new ProcessStartInfo(Percorso)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var a in argomenti) avvio.ArgumentList.Add(a);

        using var tempo = CancellationTokenSource.CreateLinkedTokenSource(ct);
        tempo.CancelAfter(limite ?? TimeSpan.FromMinutes(3));
        using var processo = Process.Start(avvio)!;
        var uscita = processo.StandardOutput.ReadToEndAsync(tempo.Token);
        var errore = processo.StandardError.ReadToEndAsync(tempo.Token);
        try
        {
            await processo.WaitForExitAsync(tempo.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            try { processo.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            return (-1, "", "rclone non ha risposto in tempo (rete assente?)");
        }
        return (processo.ExitCode, await uscita, await errore);
    }

    public async Task<string?> VersioneAsync(CancellationToken ct)
    {
        var (codice, uscita, _) = await EseguiAsync(["version"], ct, TimeSpan.FromSeconds(10));
        return codice == 0 ? uscita.Split('\n').FirstOrDefault()?.Trim() : null;
    }

    public async Task<List<RemoteRclone>> RemotiAsync(CancellationToken ct)
    {
        var (codice, uscita, _) = await EseguiAsync(["listremotes", "--long"], ct, TimeSpan.FromSeconds(10));
        return codice == 0 ? LeggiRemoti(uscita) : [];
    }

    /// <summary>Legge "rclone listremotes --long": una riga per remote, "gdrive:   drive".</summary>
    public static List<RemoteRclone> LeggiRemoti(string testo) =>
        testo.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(r => r.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .Where(p => p.Length >= 1 && p[0].EndsWith(':'))
            .Select(p => new RemoteRclone(p[0].TrimEnd(':'), p.Length > 1 ? p[1] : ""))
            .ToList();
}
