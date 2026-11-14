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
            .SelectMany(m => m.Contenuto.Carte)
            .Where(c => c.Tipo is "articolo" or "genere")
            .ToList();

        Assert.True(carte.Count >= 100);
        foreach (var c in carte)
        {
            var tipo = c.Tipo == "genere" ? TipoCarta.Genere : TipoCarta.Articolo;
            var risposta = c.Cloze ?? c.Testo.Split(' ')[0];
            var opzioni = Grammatica.Opzioni(tipo, risposta);
            Assert.True(opzioni.Count >= 3, $"{c.Id}: «{risposta}» non è un articolo riconosciuto");
            Assert.Contains(risposta, opzioni);
            Assert.False(string.IsNullOrWhiteSpace(c.Note), $"{c.Id}: manca la regola");
        }
    }
}
