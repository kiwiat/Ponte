using Ponte.Data;
using Ponte.Services;

namespace Ponte.Tests;

public class SrsTests
{
    private static StatoCarta Stato(int rip, int intervallo, double facilita = 2.5) =>
        new() { CartaId = "x", Ripetizioni = rip, Intervallo = intervallo, Facilita = facilita };

    [Fact]
    public void Carta_nuova_ricordata_torna_domani()
    {
        var p = Srs.Pianifica(null, Voto.Bene);
        Assert.Equal(1, p.Intervallo);
        Assert.Equal(1, p.Ripetizioni);
    }

    [Fact]
    public void Carta_nuova_facile_salta_a_quattro_giorni() =>
        Assert.Equal(4, Srs.Pianifica(null, Voto.Facile).Intervallo);

    [Fact]
    public void Seconda_risposta_giusta_porta_a_sei_giorni() =>
        Assert.Equal(6, Srs.Pianifica(Stato(1, 1), Voto.Bene).Intervallo);

    [Fact]
    public void Poi_l_intervallo_si_moltiplica_per_la_facilita() =>
        Assert.Equal(15, Srs.Pianifica(Stato(2, 6), Voto.Bene).Intervallo);

    [Fact]
    public void Dimenticata_ricomincia_e_diventa_piu_difficile()
    {
        var p = Srs.Pianifica(Stato(5, 40), Voto.DiNuovo);
        Assert.Equal(0, p.Ripetizioni);
        Assert.Equal(1, p.Intervallo);
        Assert.Equal(2.3, p.Facilita);
        Assert.Equal(1, p.Errori);
    }

    [Fact]
    public void La_facilita_non_scende_sotto_il_minimo() =>
        Assert.Equal(Srs.FacilitaMinima, Srs.Pianifica(Stato(3, 10, 1.35), Voto.DiNuovo).Facilita);

    [Fact]
    public void Difficile_allunga_comunque_di_almeno_un_giorno() =>
        Assert.Equal(4, Srs.Pianifica(Stato(3, 3), Voto.Difficile).Intervallo);

    [Fact]
    public void I_voti_migliori_danno_intervalli_piu_lunghi()
    {
        var s = Stato(3, 10);
        var intervalli = new[] { Voto.Difficile, Voto.Bene, Voto.Facile }.Select(v => Srs.Pianifica(s, v).Intervallo).ToList();
        Assert.Equal(intervalli.Order(), intervalli);
        Assert.Equal(intervalli.Distinct().Count(), intervalli.Count);
    }
}
