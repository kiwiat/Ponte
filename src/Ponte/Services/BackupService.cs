using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Ponte.Data;

namespace Ponte.Services;

public record FileBackup(string Nome, string Percorso, DateTime Data, long Dimensione);

/// <param name="File">Backup locale.</param>
/// <param name="FileCloud">Copia nella cartella di Google Drive, se fatta.</param>
/// <param name="Avviso">Perché la copia su Drive non è stata fatta.</param>
public record EsitoBackup(string File, string? FileCloud, string? Avviso);

/// <summary>
/// Backup del database SQLite, sullo stesso schema di LifeCore:
/// copia coerente (VACUUM INTO), verifica di integrità, rotazione, copia nella cartella di Google Drive.
/// Un file prende il nome definitivo solo dopo la verifica (.partial prima): Drive non carica mai copie a metà.
/// </summary>
public class BackupService(
    Percorsi percorsi,
    IDbContextFactory<PonteDb> fabbrica,
    TimeProvider orologio,
    ILogger<BackupService> logger)
{
    public const int ConservaLocali = 14;
    public const int ConservaCloud = 30;

    private readonly SemaphoreSlim inCorso = new(1, 1);

    /// <param name="nota">Aggiunta al nome del file, es. "prima-aggiornamento".</param>
    public async Task<EsitoBackup> EseguiAsync(string? nota = null, CancellationToken ct = default)
    {
        await inCorso.WaitAsync(ct);
        try
        {
            Directory.CreateDirectory(percorsi.CartellaBackup);
            var nome = $"ponte_{orologio.GetLocalNow():yyyy-MM-dd_HHmmss}{(nota is null ? "" : "_" + nota)}.db";
            var locale = Path.Combine(percorsi.CartellaBackup, nome);
            var parziale = locale + ".partial";
            File.Delete(parziale);

            await using (var db = await fabbrica.CreateDbContextAsync(ct))
                await db.Database.ExecuteSqlAsync($"VACUUM INTO {parziale}", ct);

            await VerificaAsync(parziale, ct);
            File.Move(parziale, locale, overwrite: true);
            Ruota(percorsi.CartellaBackup, ConservaLocali);

            var (cloud, avviso) = CopiaNelCloud(locale, nome);
            if (avviso is not null) logger.LogWarning("Backup {Nome} solo locale: {Avviso}", nome, avviso);
            else logger.LogInformation("Backup {Nome} fatto e copiato su Drive", nome);

            return new EsitoBackup(locale, cloud, avviso);
        }
        finally
        {
            inCorso.Release();
        }
    }

    private (string? File, string? Avviso) CopiaNelCloud(string locale, string nome)
    {
        var cartella = percorsi.CartellaCloud;
        if (cartella is null)
            return (null, "Google Drive per desktop non trovato: imposta Ponte:CartellaCloud in appsettings.json.");

        try
        {
            Directory.CreateDirectory(cartella);
            var destinazione = Path.Combine(cartella, nome);
            var parziale = destinazione + ".partial";
            File.Copy(locale, parziale, overwrite: true);
            File.Move(parziale, destinazione, overwrite: true);
            Ruota(cartella, ConservaCloud);
            return (destinazione, null);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return (null, $"Copia su Drive non riuscita: {e.Message}");
        }
    }

    private static async Task VerificaAsync(string file, CancellationToken ct)
    {
        await using var conn = new SqliteConnection($"Data Source={file};Mode=ReadOnly;Pooling=False");
        await conn.OpenAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "PRAGMA integrity_check";
        var esito = (string?)await cmd.ExecuteScalarAsync(ct);
        if (esito != "ok")
            throw new InvalidOperationException($"Il backup non ha superato la verifica di integrità: {esito}");
    }

    private static void Ruota(string cartella, int conserva)
    {
        foreach (var vecchio in Elenco(cartella).Skip(conserva))
            File.Delete(vecchio.Percorso);
    }

    /// <summary>Backup in una cartella, dal più recente.</summary>
    public static List<FileBackup> Elenco(string? cartella) =>
        cartella is null || !Directory.Exists(cartella)
            ? []
            : new DirectoryInfo(cartella).GetFiles("ponte_*.db")
                .Select(f => new FileBackup(f.Name, f.FullName, f.LastWriteTime, f.Length))
                .OrderByDescending(f => f.Nome)
                .ToList();

    public List<FileBackup> Locali() => Elenco(percorsi.CartellaBackup);
    public List<FileBackup> Cloud() => Elenco(percorsi.CartellaCloud);
}

/// <summary>
/// Un backup al giorno, in automatico: all'avvio e poi ogni ora controlla se l'ultimo ha più di 24 ore.
/// </summary>
public class BackupAutomatico(BackupService backup, TimeProvider orologio, ILogger<BackupAutomatico> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await Task.Delay(TimeSpan.FromSeconds(10), orologio, ct);

        while (!ct.IsCancellationRequested)
        {
            try
            {
                var ultimo = backup.Locali().FirstOrDefault();
                if (ultimo is null || orologio.GetLocalNow().DateTime - ultimo.Data > TimeSpan.FromHours(24))
                    await backup.EseguiAsync(ct: ct);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError(e, "Backup automatico non riuscito");
            }

            await Task.Delay(TimeSpan.FromHours(1), orologio, ct);
        }
    }
}
