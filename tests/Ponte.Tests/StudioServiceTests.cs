using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.FileProviders;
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

public static class Cartelle
{
    public static string Progetto()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "Ponte", "Mazzi")))
            dir = dir.Parent;
        return Path.Combine(dir!.FullName, "src", "Ponte");
    }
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
            var tipo = i % 2 == 0 ? TipoCarta.Frase : TipoCarta.Parola;
            ctx.Carte.Add(new Carta { Id = $"de-{i:00}", Lingua = "de", Testo = $"Wort Nummer {i}", Traduzione = $"parola {i}", Ordine = i, Tipo = tipo });
            ctx.Carte.Add(new Carta { Id = $"fr-{i:00}", Lingua = "fr", Testo = $"mot {i}", Traduzione = $"parola {i}", Ordine = i });
        }
        ctx.SaveChanges();
    }

    public void Dispose() => db.Dispose();

    private Task<StatoCarta> Valuta(string id, Voto voto, Direzione d = Direzione.Riconoscimento) => studio.ValutaAsync(id, d, voto);

    private void Avanza(int giorni) => orologio.Adesso = orologio.Adesso.AddDays(giorni);

    [Fact]
    public async Task Primo_giorno_solo_carte_nuove_della_lingua_attiva_in_ordine()
    {
        var sessione = await studio.CostruisciSessioneAsync();

        Assert.Equal(10, sessione.Count);
        Assert.All(sessione, e => Assert.Equal(("de", Direzione.Riconoscimento), (e.Carta.Lingua, e.Direzione)));
        Assert.Equal(Enumerable.Range(0, 10).Select(i => $"de-{i:00}"), sessione.Select(e => e.Carta.Id));
    }

    [Fact]
    public async Task Le_carte_nuove_fatte_oggi_riducono_quelle_rimaste()
    {
        foreach (var e in (await studio.CostruisciSessioneAsync()).Take(4))
            await Valuta(e.Carta.Id, Voto.Bene);

        var piano = await studio.PianoAsync();
        Assert.Equal((6, 0), (piano.Nuove, piano.Ripassi));
    }

    [Fact]
    public async Task Il_giorno_dopo_arrivano_i_ripassi_e_l_altra_lingua_in_manutenzione()
    {
        await Valuta("de-00", Voto.Difficile); // domani
        await Valuta("de-01", Voto.Facile);    // tra due settimane
        await Valuta("fr-00", Voto.Difficile);

        Avanza(1);
        var sessione = await studio.CostruisciSessioneAsync();

        Assert.Equal("de-00", sessione[0].Carta.Id);
        Assert.DoesNotContain(sessione, e => e.Carta.Id == "de-01" && e.Direzione == Direzione.Riconoscimento);
        Assert.Contains(sessione, e => e.Carta.Id == "de-01" && e.Direzione == Direzione.Produzione); // facile: passa a produzione
        Assert.Equal("fr-00", sessione[^1].Carta.Id);
        Assert.Equal(13, sessione.Count); // 1 ripasso + 10 nuove + 1 produzione + 1 manutenzione
    }

    [Fact]
    public async Task La_manutenzione_rispetta_il_limite()
    {
        for (var i = 0; i < 15; i++) await Valuta($"fr-{i:00}", Voto.Difficile);

        Avanza(1);
        Assert.Equal(10, (await studio.PianoAsync()).Manutenzione);
    }

    [Fact]
    public async Task La_produzione_si_sblocca_dopo_un_buon_riconoscimento()
    {
        await Valuta("de-00", Voto.Facile); // frase, 14 giorni
        await Valuta("de-01", Voto.Facile); // parola, 14 giorni
        await Valuta("de-02", Voto.Difficile); // frase, 1 giorno: ancora no

        var attive = await studio.CostruisciSessioneAsync(ModoSessione.Attive);

        Assert.Equal(
            [("de-00", Direzione.Completamento), ("de-01", Direzione.Produzione)],
            attive.Select(e => (e.Carta.Id, e.Direzione)));
    }

    [Fact]
    public async Task Le_frasi_passano_da_completamento_e_ascolto_alla_produzione()
    {
        var frase = new Carta { Id = "f", Lingua = "de", Testo = "Ich hätte gern einen Kaffee.", Traduzione = "", Tipo = TipoCarta.Frase };
        frase.Stati.Add(new StatoCarta { CartaId = "f", Direzione = Direzione.Riconoscimento, Intervallo = 10 });
        Assert.Equal(Direzione.Completamento, StudioService.ProssimaDirezioneAttiva(frase, 7));

        frase.Stati.Add(new StatoCarta { CartaId = "f", Direzione = Direzione.Completamento, Intervallo = 1 });
        Assert.Equal(Direzione.Ascolto, StudioService.ProssimaDirezioneAttiva(frase, 7));

        frase.Stati.Add(new StatoCarta { CartaId = "f", Direzione = Direzione.Ascolto, Intervallo = 1 });
        Assert.Null(StudioService.ProssimaDirezioneAttiva(frase, 7));

        frase.Stati[1].Intervallo = 4;
        Assert.Equal(Direzione.Produzione, StudioService.ProssimaDirezioneAttiva(frase, 7));
    }

    [Fact]
    public async Task Ogni_direzione_ha_le_sue_scadenze()
    {
        await Valuta("de-01", Voto.Facile);
        await Valuta("de-01", Voto.Difficile, Direzione.Produzione);

        Avanza(1);
        var ripasso = await studio.CostruisciSessioneAsync(ModoSessione.Ripasso);

        Assert.Equal([("de-01", Direzione.Produzione)], ripasso.Select(e => (e.Carta.Id, e.Direzione)));
    }

    [Fact]
    public async Task Il_modo_nuove_ignora_il_limite_del_giorno()
    {
        foreach (var e in await studio.CostruisciSessioneAsync()) await Valuta(e.Carta.Id, Voto.Bene);

        Assert.Equal(0, (await studio.PianoAsync()).Nuove);
        Assert.Equal(10, (await studio.CostruisciSessioneAsync(ModoSessione.Nuove)).Count);
    }

    [Fact]
    public async Task Le_carte_di_grammatica_hanno_la_loro_quota_e_non_contano_come_vocabolario()
    {
        using (var ctx = db.CreateDbContext())
        {
            for (var i = 0; i < 8; i++)
                ctx.Carte.Add(new Carta { Id = $"g-{i}", Lingua = "de", Testo = $"die Übung{i}", Traduzione = "", Tipo = TipoCarta.Genere, Cloze = "die", Ordine = i });
            ctx.SaveChanges();
        }

        var giorno = await studio.CostruisciSessioneAsync();
        Assert.Equal(10, giorno.Count(e => e.Direzione == Direzione.Riconoscimento));
        Assert.Equal(5, giorno.Count(e => e.Direzione == Direzione.Grammatica));
        Assert.All(giorno.Where(e => e.Carta.DiGrammatica), e => Assert.Equal(Direzione.Grammatica, e.Direzione));

        // Con il francese in focus si può comunque allenare la grammatica tedesca, chiedendola.
        var imp = await studio.ImpostazioniAsync();
        imp.LinguaAttiva = "fr";
        await studio.SalvaImpostazioniAsync(imp);
        Assert.Equal(8, (await studio.CostruisciSessioneAsync(ModoSessione.Grammatica, linguaGrammatica: "de")).Count);
        Assert.Empty(await studio.CostruisciSessioneAsync(ModoSessione.Grammatica)); // qui non ci sono carte francesi

        var s = await studio.StatisticheAsync();
        Assert.Equal((30, 8), (s.Lingue[0].Totale, s.Lingue[0].Grammatica));
    }

    [Fact]
    public async Task Il_tempo_si_somma_per_attivita()
    {
        await studio.AggiungiTempoAsync(StudioService.Attivita.Studio, 100);
        await studio.AggiungiTempoAsync(StudioService.Attivita.Shadowing, 30);
        await studio.AggiungiTempoAsync(StudioService.Attivita.Shadowing, 30);

        var piano = await studio.PianoAsync();
        Assert.Equal((100, 60, 0), (piano.SecondiStudio, piano.SecondiShadowing, piano.SecondiConversazione));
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
        await Valuta("de-00", Voto.Difficile);
        await Valuta("de-02", Voto.DiNuovo);
        await studio.CompletaGiornoAsync();
        await studio.AggiungiTempoAsync(StudioService.Attivita.Studio, 120);

        var s = await studio.StatisticheAsync();

        Assert.Equal((1, 2), (s.Serie, s.RipassiTotali));
        Assert.Equal(28, s.Lingue[0].MaiViste);
        Assert.Equal("A1", s.Lingue[0].Livello.Codice);
        Assert.Equal(2, s.UltimiGiorni[^1].Ripassi);
        Assert.Equal(2, s.Previsione[1].Ripassi);
        Assert.Equal(2, s.Calendario[^1].Minuti);
        Assert.Equal("de-02", s.Difficili.Single().Carta.Id);
    }
}

public class ContenutiTests
{
    [Fact]
    public void I_mazzi_del_repo_sono_validi()
    {
        var mazzi = ImportMazzi.Leggi(Path.Combine(Cartelle.Progetto(), "Mazzi"));

        Assert.True(mazzi.Where(m => m.Contenuto.Lingua == "de").Sum(m => m.Contenuto.Carte.Count) >= 500);
        Assert.True(mazzi.Where(m => m.Contenuto.Lingua == "fr").Sum(m => m.Contenuto.Carte.Count) >= 300);
        Assert.All(mazzi, m => Assert.NotEmpty(m.Contenuto.Carte));
    }

    [Fact]
    public void Nessun_testo_duplicato_nella_stessa_lingua()
    {
        var doppi = ImportMazzi.Leggi(Path.Combine(Cartelle.Progetto(), "Mazzi"))
            .SelectMany(m => m.Contenuto.Carte.Select(c => (m.Contenuto.Lingua, Testo: c.Testo.Trim().ToLowerInvariant())))
            .GroupBy(x => x).Where(g => g.Count() > 1).Select(g => g.Key.Testo).ToList();
        Assert.Empty(doppi);
    }

    [Fact]
    public void Le_parole_cloze_indicate_esistono_nella_frase()
    {
        foreach (var (_, m) in ImportMazzi.Leggi(Path.Combine(Cartelle.Progetto(), "Mazzi")))
            foreach (var c in m.Carte.Where(c => c.Cloze is not null))
                Assert.True(c.Testo.Contains(c.Cloze!), $"{c.Id}: «{c.Cloze}» non è in «{c.Testo}»");
    }

    [Fact]
    public async Task L_import_conserva_i_progressi_e_segue_l_ordine_delle_serie()
    {
        using var db = new DbDiProva();
        var import = new ImportMazzi(db, NullLogger<ImportMazzi>.Instance);
        var studio = new StudioService(db, TimeProvider.System);

        await import.EseguiAsync(Path.Combine(Cartelle.Progetto(), "Mazzi"));
        await studio.ValutaAsync("de-f001", Direzione.Riconoscimento, Voto.Bene);
        var totale = await import.EseguiAsync(Path.Combine(Cartelle.Progetto(), "Mazzi"));

        using var ctx = db.CreateDbContext();
        Assert.Equal(totale, await ctx.Carte.CountAsync());
        Assert.NotNull(await ctx.Stati.FindAsync("de-f001", Direzione.Riconoscimento));

        // La seconda parte di una serie continua l'ordine della prima.
        var ultimaDellaPrima = await ctx.Carte.Where(c => c.Mazzo == "de-parole-1").MaxAsync(c => c.Ordine);
        var primaDellaSeconda = await ctx.Carte.Where(c => c.Mazzo == "de-parole-2").MinAsync(c => c.Ordine);
        Assert.Equal(ultimaDellaPrima + 1, primaDellaSeconda);
    }

    [Fact]
    public void Risorse_e_dialoghi_si_leggono()
    {
        var risorse = Contenuti.LeggiCartella<List<Risorsa>>(Path.Combine(Cartelle.Progetto(), "Risorse")).SelectMany(x => x).ToList();
        var dialoghi = Contenuti.LeggiCartella<Dialogo>(Path.Combine(Cartelle.Progetto(), "Dialoghi")).ToList();

        Assert.Contains(risorse, r => r.Lingua == "de");
        Assert.All(risorse, r => Assert.Contains(r.Livello, Contenuti.Livelli));
        Assert.Contains(dialoghi, d => d.Lingua == "fr");
        Assert.All(dialoghi, d => Assert.All(d.Battute, b => Assert.True(
            b.Partner is not null ^ (b.Compito is not null && b.Risposta is not null), $"{d.Id}: battuta incompleta")));
        Assert.Equal(dialoghi.Count, dialoghi.Select(d => d.Id).Distinct().Count());
    }
}
