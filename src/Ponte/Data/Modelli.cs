namespace Ponte.Data;

public enum TipoCarta
{
    Parola,
    Frase,

    /// <summary>Grammatica: frase con l'articolo da scegliere ("Ich fahre mit ___ Zug").</summary>
    Articolo,

    /// <summary>Grammatica: nome di cui indovinare il genere (der/die/das).</summary>
    Genere,

    /// <summary>Grammatica: forma del verbo da scegliere tra le opzioni date nel mazzo.</summary>
    Verbo,
}

/// <summary>
/// Come si studia una carta. Ogni direzione ha il suo stato e le sue scadenze.
/// </summary>
public enum Direzione
{
    /// <summary>Vedo il testo straniero, ricordo il significato.</summary>
    Riconoscimento = 0,

    /// <summary>Vedo l'italiano, lo dico nella lingua straniera.</summary>
    Produzione = 1,

    /// <summary>Frase con una parola nascosta da scrivere.</summary>
    Completamento = 2,

    /// <summary>Carte di grammatica: scegliere l'articolo o la forma giusta.</summary>
    Grammatica = 3,

    /// <summary>Solo ascolto: sento la frase senza vederla e devo capirla.</summary>
    Ascolto = 4,
}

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

    /// <summary>Parola da nascondere nel completamento; se manca la sceglie l'app.</summary>
    public string? Cloze { get; set; }

    /// <summary>Carte a scelta (verbi): le alternative separate da "|", risposta giusta compresa.</summary>
    public string? Opzioni { get; set; }

    public bool DaUtente { get; set; }

    /// <summary>Nome del file del mazzo, senza estensione.</summary>
    public string? Mazzo { get; set; }

    /// <summary>Posizione per frequenza: le carte nuove arrivano in quest'ordine.</summary>
    public int Ordine { get; set; }

    public List<StatoCarta> Stati { get; set; } = [];

    public StatoCarta? StatoDi(Direzione d) => Stati.FirstOrDefault(s => s.Direzione == d);

    public bool DiGrammatica => Tipo is TipoCarta.Articolo or TipoCarta.Genere or TipoCarta.Verbo;

    /// <summary>La direzione con cui la carta si studia per prima.</summary>
    public Direzione DirezionePrincipale => DiGrammatica ? Direzione.Grammatica : Direzione.Riconoscimento;
}

/// <summary>
/// Dove sono arrivato con una carta in una direzione. Esiste solo dopo il primo ripasso.
/// </summary>
public class StatoCarta
{
    public required string CartaId { get; set; }
    public Direzione Direzione { get; set; }
    public int Ripetizioni { get; set; }
    public int Intervallo { get; set; }
    public int Errori { get; set; }
    public DateOnly Scadenza { get; set; }
    public DateOnly UltimoRipasso { get; set; }
    public DateOnly PrimaVolta { get; set; }

    /// <summary>SM-2: fattore di facilità.</summary>
    public double Facilita { get; set; } = 2.5;

    /// <summary>FSRS: giorni dopo cui la probabilità di ricordare scende al 90%. 0 = mai calcolata.</summary>
    public double Stabilita { get; set; }

    /// <summary>FSRS: difficoltà da 1 a 10.</summary>
    public double Difficolta { get; set; }
}

/// <summary>
/// Ogni risposta data, per statistiche e storico.
/// </summary>
public class Ripasso
{
    public int Id { get; set; }
    public required string CartaId { get; set; }
    public required string Lingua { get; set; }
    public Direzione Direzione { get; set; }
    public DateOnly Giorno { get; set; }
    public DateTime Quando { get; set; }
    public int Voto { get; set; }
    public bool Nuova { get; set; }
}

/// <summary>
/// Un giorno di studio: sessione completata (per la serie) e tempo speso.
/// </summary>
public class GiornoStudio
{
    public DateOnly Data { get; set; }
    public bool Completato { get; set; }
    public int SecondiStudio { get; set; }
    public int SecondiShadowing { get; set; }
    public int SecondiConversazione { get; set; }
}

/// <summary>
/// Una conversazione fatta con un'IA esterna (Claude o altre): il resoconto incollato in Ponte.
/// </summary>
public class SessioneIA
{
    public int Id { get; set; }
    public DateTime Data { get; set; }
    public required string Lingua { get; set; }
    public required string Tipo { get; set; }
    public string? Tema { get; set; }
    public int Minuti { get; set; }
    public int Errori { get; set; }
    public int CarteAggiunte { get; set; }
    public required string Resoconto { get; set; }
}

/// <summary>
/// Un esercizio iniziato e non ancora finito: dove ero arrivato, per riprenderlo da lì.
/// Uno per tipo ("sessione", "shadowing", "conversazione"); vale solo per il giorno in cui è iniziato.
/// </summary>
public class EsercizioInCorso
{
    public required string Tipo { get; set; }
    public DateOnly Giorno { get; set; }
    public required string Stato { get; set; }
    public DateTime Aggiornato { get; set; }
}

/// <summary>
/// Un testo da leggere portato da me: incollato o scritto dall'IA, con il quiz che l'IA ha preparato.
/// Il contenuto (testo, glossario, domande) è una Lettura serializzata in JSON.
/// </summary>
public class TestoTuo
{
    public required string Id { get; set; }
    public required string Lingua { get; set; }
    public required string Titolo { get; set; }
    public required string Json { get; set; }
    public DateTime Creato { get; set; }
}

/// <summary>Una lettura finita: quante domande giuste e quanto tempo.</summary>
public class LetturaFatta
{
    public int Id { get; set; }
    public required string TestoId { get; set; }
    public required string Lingua { get; set; }
    public DateTime Data { get; set; }
    public int Giuste { get; set; }
    public int Domande { get; set; }
    public int Secondi { get; set; }
}

public class Impostazioni
{
    public int Id { get; set; } = 1;
    public string LinguaAttiva { get; set; } = "de";
    public int NuovePerGiorno { get; set; } = 10;

    /// <summary>Nuove carte di grammatica (articoli e genere) al giorno.</summary>
    public int NuoveGrammaticaPerGiorno { get; set; } = 5;

    /// <summary>Nuove carte di produzione/completamento al giorno.</summary>
    public int NuoveAttivePerGiorno { get; set; } = 5;

    /// <summary>Una carta passa anche in produzione quando il riconoscimento arriva a questo intervallo.</summary>
    public int GiorniPerProduzione { get; set; } = 7;

    public int RipassiManutenzione { get; set; } = 10;
    public bool LetturaAutomatica { get; set; } = true;
    public double VelocitaVoce { get; set; } = 0.9;
    public int MinutiShadowing { get; set; } = 5;

    /// <summary>
    /// Riconoscimento vocale del browser (Web Speech API) mentre ci si registra.
    /// Spento di default: in Chrome l'audio va ai server di Google, in Safari alla dettatura Apple.
    /// </summary>
    public bool RiconoscimentoVocale { get; set; }

    /// <summary>"fsrs" (consigliato) oppure "sm2".</summary>
    public string Algoritmo { get; set; } = "fsrs";

    /// <summary>FSRS: probabilità di ricordare a cui fissare i ripassi (0,80-0,97).</summary>
    public double RitenzioneDesiderata { get; set; } = 0.9;

    /// <summary>Dove copiare i backup: "auto" (Google Drive o rclone), "cartella" (CartellaBackupScelta) o "locale".</summary>
    public string ModoBackup { get; set; } = "auto";

    /// <summary>Cartella scelta per i backup (disco esterno, iCloud, Dropbox…), usata con ModoBackup "cartella".</summary>
    public string? CartellaBackupScelta { get; set; }

    /// <summary>Remote di rclone da usare; se manca, il primo di tipo Google Drive.</summary>
    public string? RemotoRclone { get; set; }
}
