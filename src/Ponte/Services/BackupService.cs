using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Ponte.Data;

namespace Ponte.Services;

/// <summary>Come stanno questo computer e i backup fuori dal computer (come la sincronizzazione di LifeCore).</summary>
public enum StatoSincronizzazione
{
    /// <summary>Nessuna destinazione fuori dal computer, o non raggiungibile ora.</summary>
    NonDisponibile,

    /// <summary>Fuori dal computer non c'è ancora nessun backup.</summary>
    NessunBackup,

    /// <summary>L'ultimo backup contiene gli stessi progressi di questo computer.</summary>
    Allineato,

    /// <summary>Qui ci sono progressi nuovi: il prossimo backup li porta fuori.</summary>
    DaSalvare,

    /// <summary>Su un altro computer si è studiato dopo: va ripristinato il suo backup prima di continuare.</summary>
    DaRipristinare,

    /// <summary>Si è studiato sia qui sia su un altro computer dall'ultimo allineamento.</summary>
    Conflitto,

    /// <summary>Progressi diversi, ma non si sa da che parte siano cambiati (manca l'ultimo allineamento).</summary>
    Sconosciuto,
}

public record SituazioneBackup(
    StatoSincronizzazione Stato,
    IDestinazioneBackup? Destinazione,
    string? Problema,
    FileBackup? UltimoRemoto,
    ManifestBackup? ManifestRemoto,
    UltimoAllineamento? Allineamento,
    FileBackup? UltimoLocale)
{
    /// <summary>Stati in cui un backup automatico separerebbe ancora di più le due versioni: si aspetta una scelta.</summary>
    public bool Bloccante => Stato is StatoSincronizzazione.DaRipristinare or StatoSincronizzazione.Conflitto;

    public string? AltroComputer => ManifestRemoto?.Computer ?? UltimoRemoto?.Computer;
}

public record DiagnosiBackup(
    string Modo,
    string Sistema,
    string Computer,
    IDestinazioneBackup? Destinazione,
    string? Problema,
    string? CartellaGoogleDrive,
    string? Rclone,
    string? RcloneVersione,
    IReadOnlyList<RemoteRclone> RemotiRclone,
    IReadOnlyList<CartellaSuggerita> Suggerite,
    IReadOnlyList<string> Consigli);

/// <param name="File">Backup locale.</param>
/// <param name="Destinazione">Dove è stata messa la copia fuori dal computer, se fatta.</param>
/// <param name="Avviso">Perché la copia fuori dal computer non è stata fatta.</param>
public record EsitoBackup(string File, string? Destinazione, string? Avviso);

public record EsitoRipristino(string File, string CopiaDiSicurezza);

public enum OrigineBackup { Locale, Remoto }

/// <summary>
/// Backup del database SQLite, sullo schema di LifeCore:
/// copia coerente (VACUUM INTO) verificata, manifest con l'impronta dei progressi, rotazione per computer,
/// copia fuori dal computer (Google Drive, rclone o una cartella scelta), stato di sincronizzazione e ripristino.
/// </summary>
public class BackupService(
    Percorsi percorsi,
    IDbContextFactory<PonteDb> fabbrica,
    Rclone rclone,
    ImportMazzi importMazzi,
    TimeProvider orologio,
    ILogger<BackupService> logger)
{
    public const int ConservaLocali = 14;
    public const int ConservaRemoti = 30;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly SemaphoreSlim occupato = new(1, 1);
    private SituazioneBackup? situazione;
    private DateTime situazioneCalcolata;

    // ---------- Destinazione ----------

    private async Task<Impostazioni> ImpostazioniAsync(CancellationToken ct)
    {
        await using var db = await fabbrica.CreateDbContextAsync(ct);
        return await db.Impostazioni.AsNoTracking().FirstOrDefaultAsync(i => i.Id == 1, ct) ?? new Impostazioni();
    }

    /// <summary>La destinazione da usare secondo le impostazioni, o il motivo per cui non ce n'è una.</summary>
    public async Task<(IDestinazioneBackup? Destinazione, string? Problema)> DestinazioneAsync(CancellationToken ct = default)
    {
        var imp = await ImpostazioniAsync(ct);
        switch (imp.ModoBackup)
        {
            case "locale":
                return (null, "Hai scelto di tenere i backup solo su questo computer.");

            case "cartella":
                return string.IsNullOrWhiteSpace(imp.CartellaBackupScelta)
                    ? (null, "Non hai ancora scelto una cartella.")
                    : (new CartellaDestinazione(imp.CartellaBackupScelta, "Cartella scelta"), null);
        }

        if (percorsi.CartellaCloudConfigurata is { } configurata)
            return (new CartellaDestinazione(configurata, "Cartella in appsettings.json"), null);

        if (Percorsi.CartellaGoogleDrive(Percorsi.Home) is { } drive)
        {
            var descrizione = drive.Contains("CloudStorage") ? "Google Drive per desktop" : "Google Drive (cartella sincronizzata)";
            return (new CartellaDestinazione(drive, descrizione, creaSeManca: true), null);
        }

        if (rclone.Installato)
        {
            var remoti = await rclone.RemotiAsync(ct);
            var remote = remoti.FirstOrDefault(r => r.Nome == imp.RemotoRclone) ?? remoti.FirstOrDefault(r => r.GoogleDrive);
            if (remote is not null) return (new RcloneDestinazione(rclone, remote.Nome), null);
            return (null, "rclone è installato ma non ha un remote Google Drive.");
        }

        return (null, "Non ho trovato Google Drive né rclone.");
    }

    /// <summary>Cosa c'è su questo computer per i backup, e cosa conviene fare.</summary>
    public async Task<DiagnosiBackup> DiagnosiAsync(CancellationToken ct = default)
    {
        var imp = await ImpostazioniAsync(ct);
        var (destinazione, problema) = await DestinazioneAsync(ct);
        if (destinazione is not null && await destinazione.ControllaAsync(ct) is { } errore) problema = errore;

        var remoti = rclone.Installato ? await rclone.RemotiAsync(ct) : [];
        var versione = rclone.Installato ? await rclone.VersioneAsync(ct) : null;
        var sistema = NomiBackup.Sistema;
        var consigli = new List<string>();

        switch (imp.ModoBackup)
        {
            case "locale":
                consigli.Add("I backup restano solo su questo computer: se si rompe il disco perdi i progressi. Meglio una cartella su un disco esterno o nel cloud.");
                break;

            case "cartella" when problema is not null:
                consigli.Add($"{problema} Finché non torna disponibile i backup si fanno solo in locale, e li copio là appena ricompare.");
                break;

            case "auto" when destinazione is null:
                if (sistema == "macOS")
                {
                    consigli.Add("Installa Google Drive per desktop (google.com/drive/download), accedi con il tuo account e premi «Ricontrolla»: i backup andranno in Il mio Drive/PonteBackup.");
                }
                else if (sistema == "Linux" && !rclone.Installato)
                {
                    consigli.Add("Installa rclone: «sudo apt install rclone» (oppure le istruzioni su rclone.org/install).");
                    consigli.Add("Poi collega Google Drive: «rclone config» → n (nuovo remote) → nome «gdrive» → tipo «drive», e premi «Ricontrolla».");
                }
                else if (rclone.Installato)
                {
                    consigli.Add("rclone c'è, ma senza un remote Google Drive: lancia «rclone config» → n (nuovo remote) → tipo «drive» (nome a scelta, es. «gdrive»), poi premi «Ricontrolla».");
                }
                else
                {
                    consigli.Add("Installa Google Drive per desktop e scrivi la sua cartella in appsettings.json (Ponte:CartellaCloud).");
                }
                consigli.Add("Oppure scegli una cartella qui sotto (disco esterno, iCloud, Dropbox…): da lì in poi uso sempre quella.");
                break;

            case "auto" when problema is not null:
                consigli.Add($"{problema} Riprovo da solo al prossimo backup; intanto i backup restano in locale.");
                break;

            case "auto" when destinazione is RcloneDestinazione:
                consigli.Add($"Dopo ogni backup copio il file su {destinazione.Indirizzo} con rclone (è una cartella diversa da quella di LifeCore).");
                break;
        }

        return new DiagnosiBackup(
            imp.ModoBackup, sistema, NomiBackup.Computer, destinazione, problema,
            Percorsi.CartellaGoogleDrive(Percorsi.Home), rclone.Percorso, versione, remoti,
            Percorsi.CartelleSuggerite(Percorsi.Home), consigli);
    }

    /// <summary>Controlla che la cartella sia usabile (creandola se serve) e la imposta come destinazione dei backup.</summary>
    public async Task<string?> ScegliCartellaAsync(string cartella, CancellationToken ct = default)
    {
        cartella = cartella.Trim();
        if (cartella.StartsWith('~')) cartella = Percorsi.Home + cartella[1..];
        if (!Path.IsPathRooted(cartella)) return "Scrivi un percorso completo, ad esempio /Volumes/Disco/PonteBackup.";
        cartella = Path.GetFullPath(cartella);
        if (cartella.StartsWith(percorsi.CartellaDati, StringComparison.Ordinal))
            return "Scegli una cartella fuori da quella dei dati di Ponte, altrimenti non serve a niente.";

        if (await new CartellaDestinazione(cartella, "").ControllaAsync(ct) is { } errore) return errore;

        await using var db = await fabbrica.CreateDbContextAsync(ct);
        var imp = await db.Impostazioni.FindAsync([1], ct) ?? db.Impostazioni.Add(new Impostazioni()).Entity;
        imp.CartellaBackupScelta = cartella;
        imp.ModoBackup = "cartella";
        await db.SaveChangesAsync(ct);
        Invalida();
        return null;
    }

    public async Task ImpostaModoAsync(string modo, string? remoto, CancellationToken ct = default)
    {
        await using var db = await fabbrica.CreateDbContextAsync(ct);
        var imp = await db.Impostazioni.FindAsync([1], ct) ?? db.Impostazioni.Add(new Impostazioni()).Entity;
        imp.ModoBackup = modo is "cartella" or "locale" ? modo : "auto";
        imp.RemotoRclone = string.IsNullOrWhiteSpace(remoto) ? null : remoto;
        await db.SaveChangesAsync(ct);
        Invalida();
    }

    // ---------- Backup ----------

    /// <summary>Backup completo: locale verificato, manifest, copia fuori dal computer, rotazione, allineamento.</summary>
    /// <param name="nota">Aggiunta al nome del file, es. "prima-aggiornamento".</param>
    /// <param name="origine">Chi l'ha chiesto: "app" (a mano) o "automatico".</param>
    public async Task<EsitoBackup> EseguiAsync(string? nota = null, string origine = "app", CancellationToken ct = default)
    {
        await occupato.WaitAsync(ct);
        try
        {
            var (nome, locale, manifest) = await BackupLocaleAsync(nota, origine, conImpronta: true, ct);
            RuotaLocali();

            string? destinazioneUsata = null, avviso = null;
            var (destinazione, problema) = await DestinazioneAsync(ct);
            if (destinazione is null)
            {
                avviso = problema;
            }
            else if (await destinazione.ControllaAsync(ct) is { } errore)
            {
                avviso = errore;
            }
            else
            {
                try
                {
                    await destinazione.CaricaAsync(locale, nome, ct);
                    await destinazione.CaricaAsync(Path.Combine(percorsi.CartellaBackup, ManifestBackup.NomePer(nome)), ManifestBackup.NomePer(nome), ct);
                    await RuotaRemotiAsync(destinazione, ct);
                    destinazioneUsata = destinazione.Descrizione;
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    avviso = $"Copia su {destinazione.Descrizione} non riuscita: {e.Message}";
                }
            }

            // Da qui questo computer è allineato con questo backup.
            await SalvaAllineamentoAsync(new UltimoAllineamento("backup", nome, orologio.GetLocalNow(), manifest!.Impronta), ct);
            Invalida();

            if (avviso is not null) logger.LogWarning("Backup {Nome} solo locale: {Avviso}", nome, avviso);
            else logger.LogInformation("Backup {Nome} fatto e copiato su {Destinazione}", nome, destinazioneUsata);
            return new EsitoBackup(locale, destinazioneUsata, avviso);
        }
        finally
        {
            occupato.Release();
        }
    }

    /// <summary>
    /// Solo la copia locale, senza copiarla fuori e senza toccare l'allineamento: per la copia di sicurezza
    /// prima di un ripristino o di un aggiornamento dello schema (dove l'impronta non si può ancora leggere).
    /// </summary>
    public async Task<string> BackupDiSicurezzaAsync(string nota, CancellationToken ct = default)
    {
        await occupato.WaitAsync(ct);
        try
        {
            return (await BackupLocaleAsync(nota, "sicurezza", conImpronta: false, ct)).Percorso;
        }
        finally
        {
            occupato.Release();
        }
    }

    private async Task<(string Nome, string Percorso, ManifestBackup? Manifest)> BackupLocaleAsync(
        string? nota, string origine, bool conImpronta, CancellationToken ct)
    {
        Directory.CreateDirectory(percorsi.CartellaBackup);
        var adesso = orologio.GetLocalNow();
        var nome = NomiBackup.Nuovo(NomiBackup.Computer, adesso, nota);
        var locale = Path.Combine(percorsi.CartellaBackup, nome);
        var parziale = locale + ".partial";
        File.Delete(parziale);

        await using (var db = await fabbrica.CreateDbContextAsync(ct))
            await db.Database.ExecuteSqlAsync($"VACUUM INTO {parziale}", ct);

        await VerificaAsync(parziale, ct);
        File.Move(parziale, locale, overwrite: true);

        ManifestBackup? manifest = null;
        if (conImpronta)
        {
            await using var db = await fabbrica.CreateDbContextAsync(ct);
            manifest = new ManifestBackup(1, nome, NomiBackup.Computer, NomiBackup.Sistema, origine, adesso, await ImprontaDati.CalcolaAsync(db, ct));
            await File.WriteAllTextAsync(Path.Combine(percorsi.CartellaBackup, ManifestBackup.NomePer(nome)), manifest.Serializza(), ct);
        }
        return (nome, locale, manifest);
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

    private void RuotaLocali()
    {
        foreach (var vecchio in ElencoLocali().Skip(ConservaLocali))
        {
            File.Delete(Path.Combine(percorsi.CartellaBackup, vecchio.Nome));
            File.Delete(Path.Combine(percorsi.CartellaBackup, ManifestBackup.NomePer(vecchio.Nome)));
        }
    }

    /// <summary>Ogni computer ruota solo i propri backup: quelli degli altri computer non li tocca.</summary>
    private async Task RuotaRemotiAsync(IDestinazioneBackup destinazione, CancellationToken ct)
    {
        var miei = (await destinazione.ElencaAsync(ct)).Where(f => f.Computer == NomiBackup.Computer).ToList();
        foreach (var vecchio in miei.Skip(ConservaRemoti))
        {
            await destinazione.EliminaAsync(vecchio.Nome, ct);
            await destinazione.EliminaAsync(ManifestBackup.NomePer(vecchio.Nome), ct);
        }
    }

    public List<FileBackup> ElencoLocali() =>
        !Directory.Exists(percorsi.CartellaBackup)
            ? []
            : new DirectoryInfo(percorsi.CartellaBackup).GetFiles("ponte_*.db")
                .Select(f => NomiBackup.Leggi(f.Name, f.Length))
                .OfType<FileBackup>()
                .OrderByDescending(f => f.Data)
                .ToList();

    public async Task<List<FileBackup>> ElencoRemotiAsync(CancellationToken ct = default)
    {
        var (destinazione, _) = await DestinazioneAsync(ct);
        if (destinazione is null || await destinazione.ControllaAsync(ct) is not null) return [];
        return await destinazione.ElencaAsync(ct);
    }

    // ---------- Sincronizzazione ----------

    /// <summary>
    /// Confronta i progressi di questo computer con l'ultimo backup fuori dal computer (di qualunque computer)
    /// e con l'ultimo allineamento di questo computer. Il risultato resta valido due minuti.
    /// </summary>
    public async Task<SituazioneBackup> SituazioneAsync(bool forza = false, CancellationToken ct = default)
    {
        if (!forza && situazione is not null && orologio.GetUtcNow().UtcDateTime - situazioneCalcolata < TimeSpan.FromMinutes(2))
            return situazione;

        var allineamento = await LeggiAllineamentoAsync(ct);
        var ultimoLocale = ElencoLocali().FirstOrDefault();
        ImprontaDati attuale;
        await using (var db = await fabbrica.CreateDbContextAsync(ct))
            attuale = await ImprontaDati.CalcolaAsync(db, ct);

        var (destinazione, problema) = await DestinazioneAsync(ct);
        SituazioneBackup Risultato(StatoSincronizzazione s, FileBackup? remoto = null, ManifestBackup? manifest = null) =>
            new(s, destinazione, problema, remoto, manifest, allineamento, ultimoLocale);

        SituazioneBackup esito;
        try
        {
            if (destinazione is null || (problema = await destinazione.ControllaAsync(ct)) is not null)
            {
                esito = Risultato(StatoSincronizzazione.NonDisponibile);
            }
            else if ((await destinazione.ElencaAsync(ct)).FirstOrDefault() is not { } ultimo)
            {
                esito = Risultato(StatoSincronizzazione.NessunBackup);
            }
            else
            {
                var manifest = ManifestBackup.Leggi(await destinazione.LeggiTestoAsync(ManifestBackup.NomePer(ultimo.Nome), ct));
                // Un backup senza manifest fatto da questo computer (o dalla versione di Ponte prima dei manifest):
                // non c'è niente da ripristinare da altri, basta farne uno nuovo.
                var stato = manifest is null && (ultimo.Computer is null || ultimo.Computer == NomiBackup.Computer)
                    ? StatoSincronizzazione.DaSalvare
                    : Valuta(attuale, manifest, allineamento);
                esito = Risultato(stato, ultimo, manifest);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            problema = e.Message;
            esito = Risultato(StatoSincronizzazione.NonDisponibile);
        }

        situazione = esito;
        situazioneCalcolata = orologio.GetUtcNow().UtcDateTime;
        return esito;
    }

    public static StatoSincronizzazione Valuta(ImprontaDati attuale, ManifestBackup? ultimo, UltimoAllineamento? allineamento)
    {
        if (ultimo is null) return StatoSincronizzazione.Sconosciuto; // backup di una versione vecchia, senza manifest
        if (attuale.Firma == ultimo.Impronta.Firma) return StatoSincronizzazione.Allineato;
        // Un computer appena installato, mentre fuori ci sono progressi: va ripristinato.
        if (attuale.Vuota && !ultimo.Impronta.Vuota) return StatoSincronizzazione.DaRipristinare;
        if (allineamento is null) return StatoSincronizzazione.Sconosciuto;

        var cambiatoQui = attuale.Firma != allineamento.Impronta.Firma;
        var cambiatoFuori = ultimo.Impronta.Firma != allineamento.Impronta.Firma;
        return (cambiatoQui, cambiatoFuori) switch
        {
            (true, false) => StatoSincronizzazione.DaSalvare,
            (false, true) => StatoSincronizzazione.DaRipristinare,
            (true, true) => StatoSincronizzazione.Conflitto,
            _ => StatoSincronizzazione.Allineato,
        };
    }

    public void Invalida() => situazione = null;

    private async Task<UltimoAllineamento?> LeggiAllineamentoAsync(CancellationToken ct)
    {
        if (!File.Exists(percorsi.FileAllineamento)) return null;
        try
        {
            return JsonSerializer.Deserialize<UltimoAllineamento>(await File.ReadAllTextAsync(percorsi.FileAllineamento, ct), Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private Task SalvaAllineamentoAsync(UltimoAllineamento a, CancellationToken ct) =>
        File.WriteAllTextAsync(percorsi.FileAllineamento, JsonSerializer.Serialize(a, Json), ct);

    // ---------- Ripristino ----------

    /// <summary>
    /// Ripristina un backup (locale o fuori dal computer): verifica, copia di sicurezza dello stato attuale,
    /// ripristino a caldo del database, aggiornamento dello schema e dei mazzi, nuovo allineamento.
    /// </summary>
    public async Task<EsitoRipristino> RipristinaAsync(OrigineBackup origine, string nome, CancellationToken ct = default)
    {
        // Il nome arriva dalla pagina: si accetta solo un backup che compare negli elenchi.
        if (!NomiBackup.Valido(nome)) throw new InvalidOperationException($"Nome di backup non valido: {nome}");
        var elenco = origine == OrigineBackup.Locale ? ElencoLocali() : await ElencoRemotiAsync(ct);
        if (elenco.All(f => f.Nome != nome)) throw new InvalidOperationException($"Backup {nome} non trovato.");

        var temporaneo = Path.Combine(percorsi.CartellaDati, $"ripristino-{Guid.NewGuid():N}.db");
        try
        {
            if (origine == OrigineBackup.Locale)
            {
                File.Copy(Path.Combine(percorsi.CartellaBackup, nome), temporaneo);
            }
            else
            {
                var (destinazione, _) = await DestinazioneAsync(ct);
                await destinazione!.ScaricaAsync(nome, temporaneo, ct);
            }
            await VerificaAsync(temporaneo, ct);

            var sicurezza = await BackupDiSicurezzaAsync("prima-del-ripristino", ct);

            await occupato.WaitAsync(ct);
            try
            {
                // Ripristino a caldo con l'API di backup di SQLite: il file del database resta lo stesso.
                await using (var sorgente = new SqliteConnection($"Data Source={temporaneo};Mode=ReadOnly;Pooling=False"))
                await using (var database = new SqliteConnection($"Data Source={percorsi.Database};Pooling=False"))
                {
                    await sorgente.OpenAsync(ct);
                    await database.OpenAsync(ct);
                    sorgente.BackupDatabase(database);
                }
                SqliteConnection.ClearAllPools();

                // Un backup di una versione vecchia di Ponte va portato allo schema attuale; i mazzi si rileggono.
                await using (var db = await fabbrica.CreateDbContextAsync(ct))
                    await db.Database.MigrateAsync(ct);
                await importMazzi.EseguiAsync(percorsi.CartellaMazzi, ct);

                ImprontaDati impronta;
                await using (var db = await fabbrica.CreateDbContextAsync(ct))
                    impronta = await ImprontaDati.CalcolaAsync(db, ct);
                await SalvaAllineamentoAsync(new UltimoAllineamento("ripristino", nome, orologio.GetLocalNow(), impronta), ct);
            }
            finally
            {
                occupato.Release();
            }

            Invalida();
            logger.LogInformation("Database ripristinato da {Nome}; copia di sicurezza in {Sicurezza}", nome, sicurezza);
            return new EsitoRipristino(nome, Path.GetFileName(sicurezza));
        }
        finally
        {
            File.Delete(temporaneo);
        }
    }
}

/// <summary>
/// Backup automatico: all'avvio e poi ogni ora. Un backup al giorno di sicuro; in più, se ci sono progressi nuovi
/// e l'ultimo backup ha più di un'ora, così l'altro computer trova sempre i dati aggiornati.
/// Se un altro computer ha progressi più recenti (o c'è un conflitto) non fa nulla finché non si sceglie.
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
                var situazione = await backup.SituazioneAsync(forza: true, ct);
                var ultimo = backup.ElencoLocali().FirstOrDefault();
                var eta = ultimo is null ? TimeSpan.MaxValue : orologio.GetLocalNow().DateTime - ultimo.Data;

                if (situazione.Bloccante)
                    logger.LogWarning("Backup automatico sospeso: {Stato} (su {Computer} ci sono progressi più recenti)", situazione.Stato, situazione.AltroComputer);
                else if (eta > TimeSpan.FromHours(24)
                         || (situazione.Stato is StatoSincronizzazione.DaSalvare or StatoSincronizzazione.NessunBackup && eta > TimeSpan.FromHours(1)))
                    await backup.EseguiAsync(origine: "automatico", ct: ct);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError(e, "Backup automatico non riuscito");
            }

            await Task.Delay(TimeSpan.FromHours(1), orologio, ct);
        }
    }
}
