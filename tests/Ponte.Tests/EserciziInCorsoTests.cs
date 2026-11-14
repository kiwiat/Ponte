using Ponte.Data;
using Ponte.Services;

namespace Ponte.Tests;

public class EserciziInCorsoTests : IDisposable
{
    private readonly DbDiProva db = new();
    private readonly OrologioFinto orologio = new(new DateTimeOffset(2026, 11, 14, 9, 0, 0, TimeSpan.Zero));
    private readonly EserciziInCorso esercizi;

    public EserciziInCorsoTests() => esercizi = new EserciziInCorso(db, orologio);

    public void Dispose() => db.Dispose();

    private static StatoSessione Sessione(params string[] ids) =>
        new(ModoSessione.Giorno, ids.Select(i => new VoceCoda(i, Direzione.Riconoscimento)).ToList(), 3, 1, 90);

    [Fact]
    public async Task Una_sessione_a_meta_si_ritrova_uguale()
    {
        await esercizi.SalvaAsync(EserciziInCorso.Sessione, Sessione("a", "b", "c"));

        var ripresa = await esercizi.LeggiAsync<StatoSessione>(EserciziInCorso.Sessione);

        Assert.NotNull(ripresa);
        Assert.Equal(["a", "b", "c"], ripresa.Coda.Select(v => v.CartaId));
        Assert.Equal((3, 1, 90), (ripresa.Fatte, ripresa.Nuove, ripresa.Secondi));
    }

    [Fact]
    public async Task Salvare_di_nuovo_aggiorna_lo_stesso_esercizio()
    {
        await esercizi.SalvaAsync(EserciziInCorso.Sessione, Sessione("a", "b", "c"));
        await esercizi.SalvaAsync(EserciziInCorso.Sessione, Sessione("c"));

        Assert.Single((await esercizi.LeggiAsync<StatoSessione>(EserciziInCorso.Sessione))!.Coda);
        Assert.Equal([EserciziInCorso.Sessione], await esercizi.TipiAsync());
    }

    [Fact]
    public async Task Chiuso_non_e_piu_in_corso()
    {
        await esercizi.SalvaAsync(EserciziInCorso.Shadowing, new StatoShadowing(["x", "y"], 1));
        await esercizi.ChiudiAsync(EserciziInCorso.Shadowing);

        Assert.Null(await esercizi.LeggiAsync<StatoShadowing>(EserciziInCorso.Shadowing));
        Assert.Empty(await esercizi.TipiAsync());
    }

    [Fact]
    public async Task Quelli_dei_giorni_passati_si_scartano()
    {
        await esercizi.SalvaAsync(EserciziInCorso.Conversazione, new StatoConversazione("de-bar", 4, [1]));
        orologio.Adesso = orologio.Adesso.AddDays(1);

        Assert.Empty(await esercizi.TipiAsync());
        Assert.Null(await esercizi.LeggiAsync<StatoConversazione>(EserciziInCorso.Conversazione));
    }

    [Fact]
    public async Task I_tipi_restano_separati()
    {
        await esercizi.SalvaAsync(EserciziInCorso.Shadowing, new StatoShadowing(["x"], 0));
        await esercizi.SalvaAsync(EserciziInCorso.Conversazione, new StatoConversazione("de-bar", 2, []));

        Assert.Equal(2, (await esercizi.TipiAsync()).Count);
        Assert.Equal("de-bar", (await esercizi.LeggiAsync<StatoConversazione>(EserciziInCorso.Conversazione))!.DialogoId);
    }
}
