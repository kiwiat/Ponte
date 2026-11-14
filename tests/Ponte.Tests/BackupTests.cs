using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Ponte.Data;
using Ponte.Services;

namespace Ponte.Tests;

public class NomiERcloneTests
{
    [Fact]
    public void Il_nome_contiene_computer_data_e_nota()
    {
        var nome = NomiBackup.Nuovo("Neo", new DateTimeOffset(2026, 11, 14, 9, 5, 7, TimeSpan.Zero), "prima-del-ripristino");
        Assert.Equal("ponte_Neo_2026-11-14_090507_prima-del-ripristino.db", nome);

        var f = NomiBackup.Leggi(nome, 2048)!;
        Assert.Equal(("Neo", "prima-del-ripristino", new DateTime(2026, 11, 14, 9, 5, 7)), (f.Computer, f.Nota, f.Data));
    }

    [Fact]
    public void Legge_anche_i_nomi_della_versione_precedente()
    {
        var f = NomiBackup.Leggi("ponte_2026-11-14_140857.db", 1)!;
        Assert.Null(f.Computer);
        Assert.Equal(new DateTime(2026, 11, 14, 14, 8, 57), f.Data);
        Assert.Equal("prima-aggiornamento", NomiBackup.Leggi("ponte_2026-11-14_142652_prima-aggiornamento.db", 1)!.Nota);
    }

    [Theory]
    [InlineData("../../etc/passwd")]
    [InlineData("ponte_Neo_2026-11-14_090507.db.partial")]
    [InlineData("altro.db")]
    public void Rifiuta_i_nomi_non_validi(string nome) => Assert.False(NomiBackup.Valido(nome));

    [Fact]
    public void Legge_i_remoti_di_rclone()
    {
        var remoti = Rclone.LeggiRemoti("gdrive:        drive\nfoto:  s3\n\n");
        Assert.Equal([new RemoteRclone("gdrive", "drive"), new RemoteRclone("foto", "s3")], remoti);
        Assert.True(remoti[0].GoogleDrive);
    }

    [Fact]
    public void Legge_l_elenco_di_rclone_lsjson()
    {
        var elenco = RcloneDestinazione.LeggiElenco("""
            [{"Path":"ponte_Neo_2026-11-14_090000.db","Name":"ponte_Neo_2026-11-14_090000.db","Size":81920,"IsDir":false},
             {"Path":"ponte_Neo_2026-11-14_090000.manifest.json","Name":"ponte_Neo_2026-11-14_090000.manifest.json","Size":400,"IsDir":false},
             {"Path":"ponte_linux_2026-11-15_080000.db","Name":"ponte_linux_2026-11-15_080000.db","Size":90000,"IsDir":false}]
            """);
        Assert.Equal(["ponte_linux_2026-11-15_080000.db", "ponte_Neo_2026-11-14_090000.db"], elenco.Select(f => f.Nome));
    }
}

public class StatoSincronizzazioneTests
{
    private static ImprontaDati I(string firma, int risposte = 5) => new(firma, new() { ["Risposte"] = risposte, ["Giorni"] = 1 });

    private static ManifestBackup M(ImprontaDati i, string computer = "Altro") =>
        new(1, "x.db", computer, "Linux", "app", DateTimeOffset.Now, i);

    private static UltimoAllineamento A(ImprontaDati i) => new("backup", "x.db", DateTimeOffset.Now, i);

    [Theory]
    [InlineData("a", "a", "a", StatoSincronizzazione.Allineato)]
    [InlineData("b", "a", "a", StatoSincronizzazione.DaSalvare)]
    [InlineData("a", "b", "a", StatoSincronizzazione.DaRipristinare)]
    [InlineData("b", "c", "a", StatoSincronizzazione.Conflitto)]
    public void Confronta_qui_fuori_e_ultimo_allineamento(string qui, string fuori, string allineamento, StatoSincronizzazione atteso) =>
        Assert.Equal(atteso, BackupService.Valuta(I(qui), M(I(fuori)), A(I(allineamento))));

    [Fact]
    public void Un_computer_nuovo_e_vuoto_deve_ripristinare() =>
        Assert.Equal(StatoSincronizzazione.DaRipristinare, BackupService.Valuta(I("vuoto", risposte: 0) with { Righe = new() }, M(I("pieno")), null));

    [Fact]
    public void Senza_allineamento_e_con_dati_diversi_non_si_sa() =>
        Assert.Equal(StatoSincronizzazione.Sconosciuto, BackupService.Valuta(I("a"), M(I("b")), null));

    [Fact]
    public void Senza_manifest_non_si_sa() =>
        Assert.Equal(StatoSincronizzazione.Sconosciuto, BackupService.Valuta(I("a"), null, A(I("a"))));
}

/// <summary>Prova completa su file veri, in una cartella temporanea: backup, sincronizzazione e ripristino.</summary>
public sealed class BackupServiceTests : IDisposable
{
    private sealed class Ambiente(string radice) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Test";
        public string ApplicationName { get; set; } = "Ponte";
        public string ContentRootPath { get; set; } = radice;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class Fabbrica(string database) : IDbContextFactory<PonteDb>
    {
        public PonteDb CreateDbContext() =>
            new(new DbContextOptionsBuilder<PonteDb>().UseSqlite($"Data Source={database};Pooling=False").Options);
    }

    private readonly string radice = Path.Combine(Path.GetTempPath(), $"ponte-test-{Guid.NewGuid():N}");
    private readonly OrologioFinto orologio = new(new DateTimeOffset(2026, 11, 14, 9, 0, 0, TimeSpan.Zero));
    private readonly Percorsi percorsi;
    private readonly Fabbrica fabbrica;
    private readonly BackupService backup;
    private readonly StudioService studio;
    private string Cloud => Path.Combine(radice, "cloud");

    public BackupServiceTests()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Ponte:CartellaDati"] = Path.Combine(radice, "dati"),
            ["Ponte:CartellaCloud"] = Cloud,
            ["Ponte:CartellaMazzi"] = Path.Combine(Cartelle.Progetto(), "Mazzi"),
        }).Build();
        percorsi = new Percorsi(config, new Ambiente(radice));
        fabbrica = new Fabbrica(percorsi.Database);
        var import = new ImportMazzi(fabbrica, NullLogger<ImportMazzi>.Instance);
        backup = new BackupService(percorsi, fabbrica, new Rclone(), import, orologio, NullLogger<BackupService>.Instance);
        studio = new StudioService(fabbrica, orologio);

        using var db = fabbrica.CreateDbContext();
        db.Database.Migrate();
        import.EseguiAsync(percorsi.CartellaMazzi).GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(radice, recursive: true); } catch (IOException) { }
    }

    private async Task<int> RisposteAsync()
    {
        await using var db = fabbrica.CreateDbContext();
        return await db.Ripassi.CountAsync();
    }

    private void Avanti(int minuti) => orologio.Adesso = orologio.Adesso.AddMinutes(minuti);

    [Fact]
    public async Task Backup_progressi_nuovi_e_ripristino()
    {
        await studio.ValutaAsync("de-f001", Direzione.Riconoscimento, Voto.Bene);
        var esito = await backup.EseguiAsync();

        Assert.Equal("Cartella in appsettings.json", esito.Destinazione);
        var remoto = Assert.Single(await backup.ElencoRemotiAsync());
        Assert.Equal(NomiBackup.Computer, remoto.Computer);
        Assert.True(File.Exists(Path.Combine(Cloud, ManifestBackup.NomePer(remoto.Nome))));
        Assert.Equal(StatoSincronizzazione.Allineato, (await backup.SituazioneAsync(forza: true)).Stato);

        // Studio ancora: ci sono progressi da salvare.
        await studio.ValutaAsync("de-f002", Direzione.Riconoscimento, Voto.Bene);
        Assert.Equal(StatoSincronizzazione.DaSalvare, (await backup.SituazioneAsync(forza: true)).Stato);

        // Ripristino il backup: torno a una sola risposta, con una copia di sicurezza di prima.
        Avanti(1);
        var r = await backup.RipristinaAsync(OrigineBackup.Remoto, remoto.Nome);
        Assert.Equal(1, await RisposteAsync());
        Assert.Contains("prima-del-ripristino", r.CopiaDiSicurezza);
        Assert.Contains(backup.ElencoLocali(), f => f.Nome == r.CopiaDiSicurezza);
        Assert.Equal(StatoSincronizzazione.Allineato, (await backup.SituazioneAsync(forza: true)).Stato);
    }

    [Fact]
    public async Task Se_un_altro_computer_e_piu_avanti_va_ripristinato()
    {
        await studio.ValutaAsync("de-f001", Direzione.Riconoscimento, Voto.Bene);
        var mio = (await backup.EseguiAsync()).File;

        // Un altro computer fa un backup più recente con un progresso in più.
        Avanti(60);
        await studio.ValutaAsync("de-f002", Direzione.Riconoscimento, Voto.Bene);
        ImprontaDati impronta;
        await using (var db = fabbrica.CreateDbContext()) impronta = await ImprontaDati.CalcolaAsync(db);
        var suo = NomiBackup.Nuovo("Linux-pc", orologio.GetLocalNow(), null);
        File.Copy(percorsi.Database, Path.Combine(Cloud, suo));
        await File.WriteAllTextAsync(Path.Combine(Cloud, ManifestBackup.NomePer(suo)),
            new ManifestBackup(1, suo, "Linux-pc", "Linux", "app", orologio.GetLocalNow(), impronta).Serializza());

        // Questo computer torna allo stato del suo ultimo backup: è indietro rispetto all'altro.
        Avanti(1);
        await backup.RipristinaAsync(OrigineBackup.Locale, Path.GetFileName(mio));
        var s = await backup.SituazioneAsync(forza: true);
        Assert.Equal(StatoSincronizzazione.DaRipristinare, s.Stato);
        Assert.True(s.Bloccante);
        Assert.Equal("Linux-pc", s.AltroComputer);

        // Ripristinando il suo backup, sono allineato e ho anche il suo progresso.
        Avanti(1);
        await backup.RipristinaAsync(OrigineBackup.Remoto, suo);
        Assert.Equal(2, await RisposteAsync());
        Assert.Equal(StatoSincronizzazione.Allineato, (await backup.SituazioneAsync(forza: true)).Stato);
    }

    [Fact]
    public async Task Ogni_computer_ruota_solo_i_propri_backup()
    {
        var altro = NomiBackup.Nuovo("Altro", orologio.GetLocalNow().AddDays(-60), null);
        Directory.CreateDirectory(Cloud);
        await File.WriteAllTextAsync(Path.Combine(Cloud, altro), "x");

        for (var i = 0; i < BackupService.ConservaRemoti + 2; i++)
        {
            Avanti(1);
            await backup.EseguiAsync();
        }

        var remoti = await backup.ElencoRemotiAsync();
        Assert.Equal(BackupService.ConservaRemoti, remoti.Count(f => f.Computer == NomiBackup.Computer));
        Assert.Contains(remoti, f => f.Nome == altro);
        Assert.Equal(BackupService.ConservaLocali, backup.ElencoLocali().Count);
    }

    [Fact]
    public async Task Una_cartella_scelta_vince_e_si_controlla()
    {
        Assert.NotNull(await backup.ScegliCartellaAsync("relativa/non/valida"));
        Assert.NotNull(await backup.ScegliCartellaAsync(Path.Combine(radice, "non", "esiste", "PonteBackup")));

        var scelta = Path.Combine(radice, "disco", "PonteBackup");
        Directory.CreateDirectory(Path.GetDirectoryName(scelta)!);
        Assert.Null(await backup.ScegliCartellaAsync(scelta));

        var esito = await backup.EseguiAsync();
        Assert.Equal("Cartella scelta", esito.Destinazione);
        Assert.Single(Directory.GetFiles(scelta, "ponte_*.db"));
    }

    [Fact]
    public async Task In_modalita_locale_non_copia_fuori()
    {
        await backup.ImpostaModoAsync("locale", null);
        var esito = await backup.EseguiAsync();
        Assert.Null(esito.Destinazione);
        Assert.NotNull(esito.Avviso);
        Assert.Equal(StatoSincronizzazione.NonDisponibile, (await backup.SituazioneAsync(forza: true)).Stato);
    }
}
