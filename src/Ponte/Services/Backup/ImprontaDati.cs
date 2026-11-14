using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Ponte.Data;

namespace Ponte.Services;

/// <summary>
/// Impronta dei miei dati di studio: righe per tabella e una firma del contenuto.
/// Due database con la stessa firma contengono gli stessi progressi (come l'impronta dei manifest di LifeCore).
/// Le carte dei mazzi non contano: arrivano dai file JSON e possono cambiare con gli aggiornamenti dell'app.
/// </summary>
public record ImprontaDati(string Firma, Dictionary<string, int> Righe)
{
    /// <summary>Nessun ripasso e nessun giorno di studio: un database appena creato.</summary>
    public bool Vuota => Righe.GetValueOrDefault("Risposte") == 0 && Righe.GetValueOrDefault("Giorni") == 0;

    public static async Task<ImprontaDati> CalcolaAsync(PonteDb db, CancellationToken ct = default)
    {
        static string N(double d) => d.ToString("0.###", CultureInfo.InvariantCulture);

        var tabelle = new SortedDictionary<string, List<string>>
        {
            ["Progressi"] = (await db.Stati.AsNoTracking().ToListAsync(ct))
                .Select(s => $"{s.CartaId}|{(int)s.Direzione}|{s.Ripetizioni}|{s.Intervallo}|{s.Errori}|{s.Scadenza:yyyy-MM-dd}|{s.UltimoRipasso:yyyy-MM-dd}|{N(s.Stabilita)}|{N(s.Difficolta)}")
                .ToList(),
            ["Risposte"] = (await db.Ripassi.AsNoTracking().ToListAsync(ct))
                .Select(r => $"{r.CartaId}|{(int)r.Direzione}|{r.Quando:O}|{r.Voto}")
                .ToList(),
            ["Giorni"] = (await db.Giorni.AsNoTracking().ToListAsync(ct))
                .Select(g => $"{g.Data:yyyy-MM-dd}|{g.Completato}|{g.SecondiStudio}|{g.SecondiShadowing}|{g.SecondiConversazione}")
                .ToList(),
            ["Carte tue"] = (await db.Carte.AsNoTracking().Where(c => c.DaUtente).ToListAsync(ct))
                .Select(c => $"{c.Id}|{c.Testo}|{c.Traduzione}")
                .ToList(),
            ["Sessioni IA"] = (await db.SessioniIA.AsNoTracking().ToListAsync(ct))
                .Select(s => $"{s.Data:O}|{s.Tipo}|{s.Errori}")
                .ToList(),
        };

        // Tabelle arrivate dopo: contano solo se hanno righe, così l'impronta dei database
        // che non le usano resta quella di prima (niente falsi "da salvare" dopo un aggiornamento).
        var testiTuoi = (await db.TestiTuoi.AsNoTracking().ToListAsync(ct)).Select(t => $"{t.Id}|{t.Titolo}|{t.Json.Length}").ToList();
        if (testiTuoi.Count > 0) tabelle["Testi tuoi"] = testiTuoi;
        var letture = (await db.LettureFatte.AsNoTracking().ToListAsync(ct)).Select(l => $"{l.TestoId}|{l.Data:O}|{l.Giuste}/{l.Domande}").ToList();
        if (letture.Count > 0) tabelle["Letture"] = letture;

        var testo = new StringBuilder();
        foreach (var (nome, righe) in tabelle)
        {
            testo.Append('#').Append(nome).Append('\n');
            foreach (var riga in righe.Order(StringComparer.Ordinal)) testo.Append(riga).Append('\n');
        }

        var firma = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(testo.ToString())))[..16].ToLowerInvariant();
        return new ImprontaDati(firma, tabelle.ToDictionary(t => t.Key, t => t.Value.Count));
    }
}

/// <summary>
/// Descrizione di un backup, salvata accanto al file (.manifest.json): da quale computer viene e cosa contiene.
/// Solo numeri e impronte, nessun contenuto.
/// </summary>
public record ManifestBackup(int Versione, string File, string Computer, string Sistema, string Origine, DateTimeOffset Creato, ImprontaDati Impronta)
{
    public const string Estensione = ".manifest.json";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    /// <summary>ponte_Neo_2026-11-14_101500.db → ponte_Neo_2026-11-14_101500.manifest.json</summary>
    public static string NomePer(string fileBackup) => Path.GetFileNameWithoutExtension(fileBackup) + Estensione;

    public string Serializza() => JsonSerializer.Serialize(this, Json);

    public static ManifestBackup? Leggi(string? testo)
    {
        if (string.IsNullOrWhiteSpace(testo)) return null;
        try
        {
            return JsonSerializer.Deserialize<ManifestBackup>(testo, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

/// <summary>
/// L'ultimo momento in cui questo computer era sicuramente allineato con un backup:
/// dopo un backup fatto qui o dopo un ripristino. Sta in dati/sincronizzazione.json, quindi è diverso su ogni computer.
/// </summary>
public record UltimoAllineamento(string Tipo, string File, DateTimeOffset Quando, ImprontaDati Impronta);

/// <summary>Un file di backup, locale o remoto, con quello che si ricava dal nome.</summary>
public record FileBackup(string Nome, DateTime Data, long Dimensione, string? Computer, string? Nota);

/// <summary>
/// Nomi dei backup: ponte_{computer}_{data}_{ora}[_{nota}].db. Il computer nel nome serve con più computer
/// sullo stesso Drive: ognuno ruota solo i propri backup e si vede da dove arriva ciascuno.
/// </summary>
public static partial class NomiBackup
{
    [GeneratedRegex(@"^ponte_(?:(?<pc>[A-Za-z0-9-]+)_)?(?<data>\d{4}-\d{2}-\d{2}_\d{6})(?:_(?<nota>[a-z0-9-]+))?\.db$")]
    private static partial Regex Formato();

    public static string Nuovo(string computer, DateTimeOffset quando, string? nota) =>
        $"ponte_{computer}_{quando:yyyy-MM-dd_HHmmss}{(nota is null ? "" : "_" + nota)}.db";

    public static bool Valido(string nome) => Formato().IsMatch(nome);

    public static FileBackup? Leggi(string nome, long dimensione)
    {
        var m = Formato().Match(nome);
        if (!m.Success) return null;
        var data = DateTime.ParseExact(m.Groups["data"].Value, "yyyy-MM-dd_HHmmss", CultureInfo.InvariantCulture);
        return new FileBackup(nome, data, dimensione,
            m.Groups["pc"].Success ? m.Groups["pc"].Value : null,
            m.Groups["nota"].Success ? m.Groups["nota"].Value : null);
    }

    /// <summary>
    /// Nome stabile di questo computer. Sul Mac quello di Impostazioni di Sistema (scutil --get LocalHostName),
    /// perché il nome di rete lo assegna il router e può cambiare (come in LifeCore).
    /// </summary>
    public static string Computer => NomeComputer.Value;

    private static readonly Lazy<string> NomeComputer = new(() =>
    {
        string? nome = null;
        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            try
            {
                using var p = Process.Start(new ProcessStartInfo("scutil", "--get LocalHostName")
                {
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                });
                nome = p?.StandardOutput.ReadToEnd().Trim();
                p?.WaitForExit(3000);
            }
            catch (System.ComponentModel.Win32Exception)
            {
            }
        }
        nome = string.IsNullOrWhiteSpace(nome) ? Environment.MachineName.Split('.')[0] : nome;
        var pulito = Regex.Replace(nome, "[^A-Za-z0-9-]", "-").Trim('-');
        return pulito.Length == 0 ? "computer" : pulito;
    });

    public static string Sistema =>
        RuntimeInformation.IsOSPlatform(OSPlatform.OSX) ? "macOS"
        : RuntimeInformation.IsOSPlatform(OSPlatform.Linux) ? "Linux"
        : "Windows";
}
