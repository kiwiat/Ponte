namespace Ponte.Data;

public enum TipoCarta { Parola, Frase }

/// <summary>
/// Una flashcard: testo nella lingua che studio, traduzione in italiano.
/// Le carte dei mazzi arrivano dai file in Mazzi/ (DaUtente = false), le altre le aggiungo io.
/// </summary>
public class Carta
{
    public required string Id { get; set; }
    public required string Lingua { get; set; }
    public required string Testo { get; set; }
    public required string Traduzione { get; set; }
    public TipoCarta Tipo { get; set; }

    /// <summary>Somiglianza con inglese (tedesco) o italiano (francese), se aiuta a ricordare.</summary>
    public string? Ponte { get; set; }

    public string? Note { get; set; }
    public bool DaUtente { get; set; }

    /// <summary>Nome del file del mazzo, senza estensione.</summary>
    public string? Mazzo { get; set; }

    /// <summary>Posizione nel mazzo: le carte nuove arrivano in quest'ordine (più frequenti prima).</summary>
    public int Ordine { get; set; }

    public StatoCarta? Stato { get; set; }
}

/// <summary>
/// Dove sono arrivato con una carta. Esiste solo dopo il primo ripasso.
/// </summary>
public class StatoCarta
{
    public required string CartaId { get; set; }
    public int Ripetizioni { get; set; }
    public int Intervallo { get; set; }
    public double Facilita { get; set; } = 2.5;
    public int Errori { get; set; }
    public DateOnly Scadenza { get; set; }
    public DateOnly UltimoRipasso { get; set; }
    public DateOnly PrimaVolta { get; set; }
}

/// <summary>
/// Ogni risposta data, per statistiche e storico.
/// </summary>
public class Ripasso
{
    public int Id { get; set; }
    public required string CartaId { get; set; }
    public required string Lingua { get; set; }
    public DateOnly Giorno { get; set; }
    public DateTime Quando { get; set; }
    public int Voto { get; set; }
    public bool Nuova { get; set; }
}

/// <summary>
/// Un giorno in cui ho finito la sessione: serve per la serie di giorni consecutivi.
/// </summary>
public class GiornoStudio
{
    public DateOnly Data { get; set; }
    public bool Completato { get; set; }
}

public class Impostazioni
{
    public int Id { get; set; } = 1;
    public string LinguaAttiva { get; set; } = "de";
    public int NuovePerGiorno { get; set; } = 10;
    public int RipassiManutenzione { get; set; } = 10;
    public bool LetturaAutomatica { get; set; } = true;
    public double VelocitaVoce { get; set; } = 0.9;
}
