using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Ponte.Data;
using Ponte.Services;

namespace Ponte.Tests;

/// <summary>Orologio fermo, spostabile a mano.</summary>
public class OrologioFinto(DateTimeOffset adesso) : TimeProvider
{
    public DateTimeOffset Adesso { get; set; } = adesso;
    public override DateTimeOffset GetUtcNow() => Adesso;
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
}

/// <summary>Database SQLite in memoria, condiviso da tutti i contesti del test.</summary>
public sealed class DbDiProva : IDbContextFactory<PonteDb>, IDisposable
{
    private readonly SqliteConnection connessione = new("Data Source=:memory:");
    private readonly DbContextOptions<PonteDb> opzioni;

    public DbDiProva()
    {
        connessione.Open();
        opzioni = new DbContextOptionsBuilder<PonteDb>().UseSqlite(connessione).Options;
        using var db = CreateDbContext();
        db.Database.Migrate();
    }

    public PonteDb CreateDbContext() => new(opzioni);
    public void Dispose() => connessione.Dispose();
}

public class StudioServiceTests : IDisposable
{
    private readonly DbDiProva db = new();
    private readonly OrologioFinto orologio = new(new DateTimeOffset(2026, 11, 14, 9, 0, 0, TimeSpan.Zero));
    private readonly StudioService studio;

    public StudioServiceTests()
    {
        studio = new StudioService(db, orologio);
        using var ctx = db.CreateDbContext();
        for (var i = 0; i < 30; i++)
        {
            ctx.Carte.Add(new Carta { Id = $"de-{i:00}", Lingua = "de", Testo = $"Wort {i}", Traduzione = $"parola {i}", Ordine = i });
            ctx.Carte.Add(new Carta { Id = $"fr-{i:00}", Lingua = "fr", Testo = $"mot {i}", Traduzione = $"parola {i}", Ordine = i });
        }
        ctx.SaveChanges();
    }

    public void Dispose() => db.Dispose();

    [Fact]
    public async Task Primo_giorno_solo_carte_nuove_della_lingua_attiva_in_ordine()
    {
        var sessione = await studio.CostruisciSessioneAsync();

        Assert.Equal(10, sessione.Count);
        Assert.All(sessione, c => Assert.Equal("de", c.Lingua));
        Assert.Equal(Enumerable.Range(0, 10).Select(i => $"de-{i:00}"), sessione.Select(c => c.Id));
    }

    [Fact]
    public async Task Le_carte_nuove_fatte_oggi_riducono_quelle_rimaste()
    {
        foreach (var c in (await studio.CostruisciSessioneAsync()).Take(4))
            await studio.ValutaAsync(c.Id, Voto.Bene);

        var piano = await studio.PianoAsync();
        Assert.Equal(6, piano.Nuove);
        Assert.Equal(0, piano.Ripassi);
    }

    [Fact]
    public async Task Il_giorno_dopo_arrivano_i_ripassi_e_l_altra_lingua_in_manutenzione()
    {
        await studio.ValutaAsync("de-00", Voto.Bene);
        await studio.ValutaAsync("de-01", Voto.Facile); // torna tra 4 giorni
        await studio.ValutaAsync("fr-00", Voto.Bene);

        orologio.Adesso = orologio.Adesso.AddDays(1);
        var sessione = await studio.CostruisciSessioneAsync();

        Assert.Equal("de-00", sessione[0].Id);
        Assert.DoesNotContain(sessione, c => c.Id == "de-01");
        Assert.Equal("fr-00", sessione[^1].Id);
        Assert.Equal(12, sessione.Count); // 1 ripasso + 10 nuove + 1 manutenzione
    }

    [Fact]
    public async Task La_manutenzione_rispetta_il_limite()
    {
        for (var i = 0; i < 15; i++) await studio.ValutaAsync($"fr-{i:00}", Voto.Bene);

        orologio.Adesso = orologio.Adesso.AddDays(1);
        var piano = await studio.PianoAsync();

        Assert.Equal(10, piano.Manutenzione);
    }

    [Fact]
    public void La_serie_conta_i_giorni_consecutivi_e_non_si_rompe_prima_di_sera()
    {
        var oggi = new DateOnly(2026, 11, 14);
        var giorni = new HashSet<DateOnly> { oggi.AddDays(-1), oggi.AddDays(-2), oggi.AddDays(-4) };

        Assert.Equal(2, StudioService.Serie(giorni, oggi));
        giorni.Add(oggi);
        Assert.Equal(3, StudioService.Serie(giorni, oggi));
        Assert.Equal(3, StudioService.SerieMigliore(giorni));
    }

    [Fact]
    public async Task Le_statistiche_si_calcolano()
    {
        await studio.ValutaAsync("de-00", Voto.Bene);
        await studio.CompletaGiornoAsync();

        var s = await studio.StatisticheAsync();

        Assert.Equal(1, s.Serie);
        Assert.Equal(1, s.RipassiTotali);
        Assert.Equal(29, s.Lingue[0].MaiViste);
        Assert.Equal(1, s.UltimiGiorni[^1].Ripassi);
        Assert.Equal(1, s.Previsione[1].Ripassi);
    }
}

public class MazziTests
{
    private static string CartellaMazzi()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "Ponte", "Mazzi")))
            dir = dir.Parent;
        return Path.Combine(dir!.FullName, "src", "Ponte", "Mazzi");
    }

    [Fact]
    public void I_mazzi_del_repo_sono_validi()
    {
        var mazzi = ImportMazzi.Leggi(CartellaMazzi());

        Assert.Contains(mazzi, m => m.Contenuto.Lingua == "de");
        Assert.Contains(mazzi, m => m.Contenuto.Lingua == "fr");
        Assert.All(mazzi, m => Assert.NotEmpty(m.Contenuto.Carte));
    }

    [Fact]
    public async Task L_import_conserva_i_progressi()
    {
        using var db = new DbDiProva();
        var import = new ImportMazzi(db, NullLogger<ImportMazzi>.Instance);
        var studio = new StudioService(db, TimeProvider.System);

        await import.EseguiAsync(CartellaMazzi());
        await studio.ValutaAsync("de-f001", Voto.Bene);
        var totale = await import.EseguiAsync(CartellaMazzi());

        using var ctx = db.CreateDbContext();
        Assert.Equal(totale, await ctx.Carte.CountAsync());
        Assert.NotNull(await ctx.Stati.FindAsync("de-f001"));
    }
}
