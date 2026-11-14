using Ponte.Services;

namespace Ponte.Tests;

public class LettureTests
{
    private static List<Lettura> TestiDiPonte() =>
        Contenuti.LeggiCartella<Lettura>(Path.Combine(Cartelle.Progetto(), "Letture")).ToList();

    [Fact]
    public void I_testi_di_Ponte_sono_coerenti()
    {
        var testi = TestiDiPonte();
        Assert.True(testi.Count >= 16);
        Assert.Equal(testi.Count, testi.Select(t => t.Id).Distinct().Count());
        foreach (var t in testi)
        {
            Assert.Contains(t.Lingua, new[] { "de", "fr" });
            Assert.Contains(t.Livello, Contenuti.Livelli);
            Assert.NotEmpty(t.Paragrafi);
            Assert.NotEmpty(t.Glossario);
            Assert.True(t.Domande.Count >= 5, t.Id);
            foreach (var d in t.Domande)
            {
                switch (d.Tipo)
                {
                    case Domanda.VeroFalso: Assert.Contains(d.Risposta, new[] { "V", "F" }); break;
                    case Domanda.Scelta: Assert.Contains(d.Risposta, d.Opzioni!); break;
                    case Domanda.Aperta: Assert.False(string.IsNullOrWhiteSpace(d.Risposta)); break;
                    default: Assert.Fail($"{t.Id}: tipo {d.Tipo}"); break;
                }
            }
            if (t.Origine == "classico") Assert.NotNull(t.Fonte);
        }
        foreach (var lingua in new[] { "de", "fr" })
            foreach (var livello in Contenuti.Livelli)
                Assert.Contains(testi, t => t.Lingua == lingua && t.Livello == livello);
    }

    [Fact]
    public void Legge_un_quiz_ben_formato()
    {
        var q = Letture.LeggiQuiz("""
            Ecco il quiz!

            === PONTE QUIZ ===
            LINGUA: de
            TITOLO: Ein Tag in Berlin
            LIVELLO: A2
            GLOSSARIO:
            - die Ausstellung = la mostra | exhibition
            - sich verlaufen = perdersi
            DOMANDE:
            V/F: Anna wohnt in Berlin. => F | perché: abita a Monaco
            SCELTA: Warum ist Anna müde? | Sie hat schlecht geschlafen | Sie ist viel gelaufen* | Sie hat Hunger | perché: ha camminato tanto
            APERTA: Was macht Anna am Abend? => Sie geht mit Freunden essen.
            === FINE QUIZ ===
            Buona lettura!
            """);

        Assert.True(q.Trovato);
        Assert.Equal("de", q.Lingua);
        Assert.Equal("Ein Tag in Berlin", q.Titolo);
        Assert.Equal("A2", q.Livello);
        Assert.Equal(2, q.Glossario.Count);
        Assert.Equal("exhibition", q.Glossario[0].Ponte);
        Assert.Null(q.Glossario[1].Ponte);
        Assert.Equal(3, q.Domande.Count);
        Assert.Equal(new Domanda(Domanda.VeroFalso, "Anna wohnt in Berlin.", "F", null, "abita a Monaco"), q.Domande[0]);
        Assert.Equal("Sie ist viel gelaufen", q.Domande[1].Risposta);
        Assert.Equal(3, q.Domande[1].Opzioni!.Count);
        Assert.Equal("ha camminato tanto", q.Domande[1].Perche);
        Assert.Equal(Domanda.Aperta, q.Domande[2].Tipo);
        Assert.Equal(0, q.Scartate);
        Assert.Empty(q.Paragrafi);
    }

    [Fact]
    public void Tollera_markdown_elenchi_e_righe_rotte()
    {
        var q = Letture.LeggiQuiz("""
            **=== PONTE QUIZ ===**
            **Titolo:** Le marché
            Livello: livello B1
            **DOMANDE**
            1. **V/F:** Le marché ouvre à 8h. => Vrai
            2. Vero/Falso: oops niente risposta
            3. SCELTA: Qui parle ? | *Le vendeur | La cliente
            4. APERTA: senza freccia
            - SCELTA: Nessuna giusta | a | b
            === FINE QUIZ ===
            """);

        Assert.True(q.Trovato);
        Assert.Equal("Le marché", q.Titolo);
        Assert.Equal("B1", q.Livello);
        Assert.Equal(2, q.Domande.Count);
        Assert.Equal("V", q.Domande[0].Risposta);
        Assert.Equal("Le vendeur", q.Domande[1].Risposta);
        Assert.Equal(3, q.Scartate);
    }

    [Fact]
    public void Con_scrivimelo_legge_anche_il_testo_in_paragrafi()
    {
        var q = Letture.LeggiQuiz("""
            === PONTE QUIZ ===
            LINGUA: fr
            TITOLO: Chez mamie
            LIVELLO: A1
            TESTO:
            Je vais chez ma grand-mère.
            Elle habite à Lyon.

            Elle fait un gâteau.
            GLOSSARIO:
            - le gâteau = la torta
            DOMANDE:
            V/F: La grand-mère habite à Paris. => F
            === FINE QUIZ ===
            """);

        Assert.Equal(["Je vais chez ma grand-mère. Elle habite à Lyon.", "Elle fait un gâteau."], q.Paragrafi);
        Assert.Single(q.Glossario);
        Assert.Single(q.Domande);
    }

    [Fact]
    public void Un_testo_qualsiasi_non_e_un_quiz()
    {
        var q = Letture.LeggiQuiz("Ciao, come stai? Oggi ho letto un bel libro.");
        Assert.False(q.Trovato);
        Assert.Empty(q.Domande);
    }

    [Fact]
    public void Corregge_le_risposte()
    {
        var vf = new Domanda(Domanda.VeroFalso, "x", "F");
        var scelta = new Domanda(Domanda.Scelta, "x", "b", ["a", "b", "c"]);
        var aperta = new Domanda(Domanda.Aperta, "x", "Sie geht mit Freunden essen.");

        Assert.True(Letture.Giusta(vf, "f"));
        Assert.False(Letture.Giusta(vf, "V"));
        Assert.False(Letture.Giusta(vf, null));
        Assert.True(Letture.Giusta(scelta, "b"));
        Assert.False(Letture.Giusta(scelta, "a"));
        Assert.True(Letture.Giusta(aperta, "sie geht mit freunden essen"));
        Assert.False(Letture.Giusta(aperta, "Sie schläft."));
        Assert.True(Letture.Giusta(aperta, "Sie schläft.", autovalutata: true)); // decido io
        Assert.False(Letture.Giusta(aperta, "sie geht mit freunden essen", autovalutata: false));
    }

    [Fact]
    public void Divide_frasi_e_versi()
    {
        Assert.Equal(["Markus seufzt.", "Er kauft sich einen Kaffee und wartet."],
            Letture.Frasi("Markus seufzt. Er kauft sich einen Kaffee und wartet."));
        Assert.Equal(["Am Bahnsteig hört er: „Der ICE hat Verspätung.“", "Markus seufzt."],
            Letture.Frasi("Am Bahnsteig hört er: „Der ICE hat Verspätung.“ Markus seufzt."));
        Assert.Equal(["La cigale, ayant chanté", "Tout l'été,"], Letture.Frasi("La cigale, ayant chanté\nTout l'été,", versi: true));
    }

    [Fact]
    public void Segna_le_parole_non_sentite()
    {
        var non = Letture.NonSentite("Der Zug hat Verspätung.", "der zug hat");
        Assert.Equal(["verspatung"], non);
    }

    [Fact]
    public void Il_prompt_contiene_testo_livello_e_formato()
    {
        var mio = Letture.Prompt(new StatoLetturaIA(ModoLetturaIA.MioTesto, "de", "B1", "Ein kurzer Text.", null, null, null, ""));
        Assert.Contains("Ein kurzer Text.", mio);
        Assert.Contains("B1", mio);
        Assert.Contains("=== PONTE QUIZ ===", mio);
        Assert.DoesNotContain("TESTO:", mio);

        var scritto = Letture.Prompt(new StatoLetturaIA(ModoLetturaIA.Scrivimelo, "fr", "A2", null, null, null, "Un anniversaire en famille", ""));
        Assert.Contains("Un anniversaire en famille", scritto);
        Assert.Contains("TESTO:", scritto);
        Assert.Contains("francese", scritto);
    }
}
