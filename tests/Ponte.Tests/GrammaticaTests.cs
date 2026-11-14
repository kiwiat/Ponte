using Ponte.Data;
using Ponte.Services;

namespace Ponte.Tests;

public class GrammaticaTests
{
    [Fact]
    public void Le_opzioni_sono_della_stessa_famiglia_della_risposta()
    {
        Assert.Equal(["der", "die", "das", "den", "dem", "des"], Grammatica.Opzioni(TipoCarta.Articolo, "dem"));
        Assert.Equal(["ein", "eine", "einen", "einem", "einer", "eines"], Grammatica.Opzioni(TipoCarta.Articolo, "einen"));
        Assert.Contains("zur", Grammatica.Opzioni(TipoCarta.Articolo, "zum"));
        Assert.Equal(["der", "die", "das"], Grammatica.Opzioni(TipoCarta.Genere, "die"));
    }

    [Fact]
    public void A_inizio_frase_le_opzioni_hanno_la_maiuscola() =>
        Assert.Equal("Den", Grammatica.Opzioni(TipoCarta.Articolo, "Den")[3]);

    [Fact]
    public void Il_cloze_preferisce_la_parola_con_le_stesse_maiuscole()
    {
        var carta = new Carta { Id = "a", Lingua = "de", Testo = "Der Mann gibt der Frau eine Blume.", Traduzione = "", Tipo = TipoCarta.Articolo, Cloze = "der" };
        var b = Completamento.Buca(carta);
        Assert.Equal(("Der Mann gibt ", "der", " Frau eine Blume."), (b.Prima, b.Nascosta, b.Dopo));
    }

    [Fact]
    public void Le_carte_di_grammatica_del_repo_hanno_opzioni_valide()
    {
        var carte = ImportMazzi.Leggi(Path.Combine(Cartelle.Progetto(), "Mazzi"))
            .SelectMany(m => m.Contenuto.Carte.Select(c => (m.Contenuto.Lingua, Carta: c)))
            .Where(x => x.Carta.Tipo is "articolo" or "genere" or "verbo")
            .ToList();

        Assert.True(carte.Count(x => x.Lingua == "de") >= 150);
        Assert.True(carte.Count(x => x.Lingua == "fr") >= 120);
        foreach (var (lingua, c) in carte)
        {
            var tipo = c.Tipo switch { "genere" => TipoCarta.Genere, "verbo" => TipoCarta.Verbo, _ => TipoCarta.Articolo };
            var risposta = c.Cloze ?? c.Testo.Split(' ')[0];
            var carta = new Carta { Id = c.Id, Lingua = lingua, Testo = c.Testo, Traduzione = c.Traduzione, Tipo = tipo,
                Cloze = c.Cloze ?? (tipo == TipoCarta.Genere ? risposta : null), Opzioni = c.Opzioni is null ? null : string.Join("|", c.Opzioni) };
            Assert.Equal(risposta, Completamento.Buca(carta).Nascosta);
            var opzioni = Grammatica.Opzioni(carta, risposta);
            Assert.True(opzioni.Count >= 2, $"{c.Id}: «{risposta}» non è un articolo riconosciuto");
            Assert.Contains(risposta, opzioni);
            Assert.False(string.IsNullOrWhiteSpace(c.Note), $"{c.Id}: manca la regola");
        }
    }

    [Fact]
    public void Le_opzioni_dei_verbi_sono_quelle_del_mazzo_in_ordine_alfabetico()
    {
        var carta = new Carta { Id = "v", Lingua = "de", Testo = "Du sprichst gut.", Traduzione = "", Tipo = TipoCarta.Verbo,
            Cloze = "sprichst", Opzioni = "spricht|sprichst|sprechen|sprechst" };
        Assert.Equal(["sprechen", "sprechst", "sprichst", "spricht"], Grammatica.Opzioni(carta, "sprichst"));
    }

    [Fact]
    public void In_francese_il_genere_si_sceglie_tra_le_e_la_e_il_cloze_regge_le_elisioni()
    {
        var genere = new Carta { Id = "g", Lingua = "fr", Testo = "la nation", Traduzione = "", Tipo = TipoCarta.Genere, Cloze = "la" };
        Assert.Equal(["le", "la"], Grammatica.Opzioni(genere, "la"));

        var elisione = new Carta { Id = "a", Lingua = "fr", Testo = "Tu veux de l'eau ?", Traduzione = "", Tipo = TipoCarta.Articolo, Cloze = "de l'" };
        var b = Completamento.Buca(elisione);
        Assert.Equal(("Tu veux ", "de l'", "eau ?"), (b.Prima, b.Nascosta, b.Dopo));
    }
}
