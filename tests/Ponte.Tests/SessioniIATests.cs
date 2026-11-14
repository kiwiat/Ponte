using Ponte.Data;
using Ponte.Services;

namespace Ponte.Tests;

public class SessioniIATests
{
    private static ProfiloStudio Profilo() => new(
        Lingue.Tedesco, new Livello("A2", "elementare"), 180, 260, 88, 74, null,
        [new Carta { Id = "a", Lingua = "de", Testo = "der Bahnhof", Traduzione = "la stazione" }],
        [new CartaDifficile(new Carta { Id = "b", Lingua = "de", Testo = "die Rechnung", Traduzione = "il conto" }, 3)],
        [new ErroreIA("mit der Zug", "mit dem Zug", null, null)],
        2);

    [Fact]
    public void Il_prompt_contiene_livello_parole_scenario_e_formato()
    {
        var prompt = SessioniIA.Prompt(Profilo(), new OpzioniSessioneIA("de", TipoSessioneIA.GiocoDiRuolo, "Dal medico", 15, true));

        Assert.Contains("A2", prompt);
        Assert.Contains("der Bahnhof (la stazione)", prompt);
        Assert.Contains("die Rechnung", prompt);
        Assert.Contains("mit der Zug → mit dem Zug", prompt);
        Assert.Contains("Dal medico", prompt);
        Assert.Contains("modalità vocale", prompt);
        Assert.Contains("=== PONTE REPORT ===", prompt);
        Assert.Contains("74% di risposte giuste", prompt);
        Assert.DoesNotContain("verbi:", prompt); // precisione dei verbi non ancora disponibile
    }

    [Fact]
    public void Legge_un_resoconto_ben_formato()
    {
        var r = SessioniIA.LeggiResoconto("""
            Ecco il resoconto!

            === PONTE REPORT ===
            LINGUA: de
            ERRORI:
            - detto: Ich fahre mit der Zug | corretto: Ich fahre mit dem Zug | traduzione: Vado in treno | regola: mit vuole il dativo
            - detto: Ich habe nach Berlin gefahren | corretto: Ich bin nach Berlin gefahren | traduzione: Sono andato a Berlino | regola: movimento → sein
            FRASI:
            - Ich hätte gern einen Termin. | Vorrei un appuntamento.
            PAROLE:
            - der Termin | l'appuntamento
            DA MIGLIORARE:
            - Ripassa i verbi di movimento con sein.
            === FINE REPORT ===
            """);

        Assert.True(r.Trovato);
        Assert.Equal("de", r.Lingua);
        Assert.Equal(2, r.Errori.Count);
        Assert.Equal(("Ich fahre mit dem Zug", "mit vuole il dativo"), (r.Errori[0].Corretto, r.Errori[0].Regola));
        Assert.Equal(new VoceIA("Ich hätte gern einen Termin.", "Vorrei un appuntamento."), r.Frasi.Single());
        Assert.Equal("der Termin", r.Parole.Single().Testo);
        Assert.Single(r.DaMigliorare);
    }

    [Fact]
    public void Tollera_markdown_numeri_e_campi_senza_etichetta()
    {
        var r = SessioniIA.LeggiResoconto("""
            **=== PONTE REPORT ===**
            **ERRORI:**
            1. Ich bin 40 Jahre | Ich bin 40 Jahre alt | Ho 40 anni | l'età vuole "alt"
            **FRASI:**
            * `Wie bitte?` | Come, scusi?
            PAROLE:
            - <parola in tedesco> | <traduzione italiana>
            """);

        Assert.Equal("Ich bin 40 Jahre alt", r.Errori.Single().Corretto);
        Assert.Equal("Wie bitte?", r.Frasi.Single().Testo);
        Assert.Empty(r.Parole); // il segnaposto del modello non è una parola
    }

    [Fact]
    public void Senza_resoconto_non_trova_niente()
    {
        var r = SessioniIA.LeggiResoconto("Ciao! Come posso aiutarti oggi?");
        Assert.False(r.Trovato);
        Assert.True(r.Vuoto);
    }
}
