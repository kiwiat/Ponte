using Ponte.Data;
using Ponte.Services;

namespace Ponte.Tests;

public class Sm2Tests
{
    private static StatoCarta Stato(int rip, int intervallo, double facilita = 2.5) =>
        new() { CartaId = "x", Ripetizioni = rip, Intervallo = intervallo, Facilita = facilita };

    [Fact]
    public void Carta_nuova_ricordata_torna_domani() => Assert.Equal(1, Sm2.Pianifica(null, Voto.Bene).Intervallo);

    [Fact]
    public void Seconda_risposta_giusta_porta_a_sei_giorni() => Assert.Equal(6, Sm2.Pianifica(Stato(1, 1), Voto.Bene).Intervallo);

    [Fact]
    public void Poi_l_intervallo_si_moltiplica_per_la_facilita() => Assert.Equal(15, Sm2.Pianifica(Stato(2, 6), Voto.Bene).Intervallo);

    [Fact]
    public void Dimenticata_ricomincia_e_diventa_piu_difficile()
    {
        var p = Sm2.Pianifica(Stato(5, 40), Voto.DiNuovo);
        Assert.Equal((0, 1, 2.3, 1), (p.Ripetizioni, p.Intervallo, p.Facilita, p.Errori));
    }

    [Fact]
    public void La_facilita_non_scende_sotto_il_minimo() =>
        Assert.Equal(Sm2.FacilitaMinima, Sm2.Pianifica(Stato(3, 10, 1.35), Voto.DiNuovo).Facilita);
}

public class FsrsTests
{
    private static readonly DateOnly Oggi = new(2026, 11, 14);
    private static readonly Impostazioni Imp = new();

    private static StatoCarta Dopo(StatoCarta? stato, Voto voto, DateOnly giorno)
    {
        var p = Pianificatore.Pianifica(stato, voto, giorno, Imp);
        return new StatoCarta
        {
            CartaId = "x", Ripetizioni = p.Ripetizioni, Intervallo = p.Intervallo, Facilita = p.Facilita, Errori = p.Errori,
            Stabilita = p.Stabilita, Difficolta = p.Difficolta, UltimoRipasso = giorno, Scadenza = giorno.AddDays(p.Intervallo),
        };
    }

    [Fact]
    public void Carta_nuova_intervalli_dai_parametri_predefiniti() =>
        Assert.Equal([1, 1, 4, 14], Pianificatore.Anteprima(null, Oggi, Imp));

    [Fact]
    public void A_ritenzione_90_l_intervallo_coincide_con_la_stabilita() =>
        Assert.Equal(10, Fsrs.Intervallo(10, 0.9));

    [Fact]
    public void Gli_intervalli_crescono_a_ogni_risposta_giusta()
    {
        var s = Dopo(null, Voto.Bene, Oggi);
        var intervalli = new List<int> { s.Intervallo };
        for (var i = 0; i < 4; i++)
        {
            s = Dopo(s, Voto.Bene, s.Scadenza);
            intervalli.Add(s.Intervallo);
        }
        Assert.Equal(intervalli.Order(), intervalli);
        Assert.True(intervalli[^1] > 60, string.Join(",", intervalli));
    }

    [Fact]
    public void Dimenticare_riduce_la_stabilita_e_aumenta_la_difficolta()
    {
        var s = Dopo(Dopo(null, Voto.Bene, Oggi), Voto.Bene, Oggi.AddDays(4));
        var dopoErrore = Dopo(s, Voto.DiNuovo, s.Scadenza);
        Assert.True(dopoErrore.Stabilita < s.Stabilita);
        Assert.True(dopoErrore.Difficolta > s.Difficolta);
        Assert.Equal(1, dopoErrore.Intervallo);
        Assert.Equal(0, dopoErrore.Ripetizioni);
    }

    [Fact]
    public void Anteprima_sempre_in_ordine_crescente()
    {
        var s = Dopo(Dopo(null, Voto.Difficile, Oggi), Voto.Difficile, Oggi.AddDays(1));
        var a = Pianificatore.Anteprima(s, s.Scadenza, Imp);
        Assert.True(a[1] < a[2] && a[2] < a[3], string.Join(",", a));
    }

    [Fact]
    public void Una_carta_studiata_con_SM2_passa_a_FSRS_senza_ripartire_da_zero()
    {
        var sm2 = new StatoCarta { CartaId = "x", Ripetizioni = 4, Intervallo = 30, Facilita = 2.5, UltimoRipasso = Oggi.AddDays(-30) };
        Assert.True(Pianificatore.Pianifica(sm2, Voto.Bene, Oggi, Imp).Intervallo > 30);
    }

    [Fact]
    public void Ritenzione_piu_alta_intervalli_piu_corti() =>
        Assert.True(Fsrs.Intervallo(20, 0.95) < Fsrs.Intervallo(20, 0.85));
}

public class CompletamentoTests
{
    private static Carta Frase(string testo, string? cloze = null) =>
        new() { Id = "f", Lingua = "de", Testo = testo, Traduzione = "", Tipo = TipoCarta.Frase, Cloze = cloze };

    [Fact]
    public void Nasconde_la_parola_piu_lunga()
    {
        var b = Completamento.Buca(Frase("Ich hätte gern einen Kaffee."));
        Assert.Equal(("Ich hätte gern einen ", "Kaffee", "."), (b.Prima, b.Nascosta, b.Dopo));
    }

    [Fact]
    public void Usa_la_parola_indicata_nel_mazzo()
    {
        var b = Completamento.Buca(Frase("Ich hätte gern einen Kaffee.", "hätte"));
        Assert.Equal(("Ich ", "hätte", " gern einen Kaffee."), (b.Prima, b.Nascosta, b.Dopo));
    }

    [Theory]
    [InlineData("Kaffee", "Kaffee", EsitoRisposta.Esatta)]
    [InlineData(" kaffee ", "Kaffee", EsitoRisposta.Esatta)]
    [InlineData("hatte", "hätte", EsitoRisposta.Quasi)]
    [InlineData("haette", "hätte", EsitoRisposta.Quasi)]
    [InlineData("Strasse", "Straße", EsitoRisposta.Quasi)]
    [InlineData("tres", "très", EsitoRisposta.Quasi)]
    [InlineData("Kafee", "Kaffee", EsitoRisposta.Quasi)]
    [InlineData("Tee", "Kaffee", EsitoRisposta.Sbagliata)]
    [InlineData("", "Kaffee", EsitoRisposta.Sbagliata)]
    public void Confronta_le_risposte(string risposta, string attesa, EsitoRisposta esito) =>
        Assert.Equal(esito, Completamento.Confronta(risposta, attesa));

    [Fact]
    public void Somiglianza_conta_le_parole_ritrovate()
    {
        Assert.Equal(100, Completamento.Somiglianza("ich hätte gern einen Kaffee", "Ich hätte gern einen Kaffee."));
        Assert.Equal(60, Completamento.Somiglianza("ich hätte einen", "Ich hätte gern einen Kaffee."));
    }
}
