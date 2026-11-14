namespace Ponte.Services;

/// <summary>
/// Un consiglio di metodo al giorno, dalle strategie dei poliglotti.
/// </summary>
public static class Consigli
{
    public static readonly (string Titolo, string Testo)[] Tutti =
    [
        ("Ad alta voce, sempre",
         "Quando appare una carta, leggila ad alta voce prima di girarla. Pronunciare attiva la memoria motoria e ti prepara a parlare davvero."),
        ("Sii onesto con i voti",
         "Se hai esitato a lungo, premi \"Difficile\"; se non ti veniva, \"Di nuovo\". L'algoritmo funziona solo se i voti sono sinceri."),
        ("Frasi, non parole isolate",
         "Una parola dentro una frase porta con sé grammatica, articolo e contesto. Per questo il mazzo alterna frasi e parole."),
        ("Pochi minuti ogni giorno",
         "20 minuti al giorno battono 2 ore la domenica: la memoria si consolida con il sonno tra una sessione e l'altra."),
        ("Impara l'articolo con il nome",
         "In tedesco non esiste \"Tisch\": esiste \"der Tisch\". I colori ti aiutano: der blu, die rosso, das verde."),
        ("Usa i ponti",
         "Il tedesco è parente stretto dell'inglese (Haus/house, trinken/drink), il francese dell'italiano (semaine/settimana). Cercali sempre."),
        ("Input comprensibile",
         "Ascolta ogni giorno qualcosa che capisci al 70-80%: podcast per principianti, video con sottotitoli nella lingua che studi."),
        ("Shadowing",
         "Ascolta una frase e ripetila subito sopra l'audio, imitando ritmo e intonazione. È il modo più rapido per sbloccare la pronuncia."),
        ("Parla da solo",
         "Descrivi a voce quello che fai (\"Ich koche jetzt Kaffee\"). Sembra strano, ma è conversazione gratuita, ogni giorno."),
        ("Crea le tue carte",
         "Quando incontri una frase utile in un film o in una chat, aggiungila nelle Carte: quelle che ti servono davvero si ricordano meglio."),
        ("Non temere gli errori",
         "Chi parla sbagliando impara più di chi aspetta di essere perfetto. L'obiettivo è comunicare, non fare bella figura."),
        ("Un'abitudine fissa",
         "Lega la sessione a qualcosa che fai già (il caffè del mattino, la pausa pranzo): la serie di giorni farà il resto."),
    ];

    public static (string Titolo, string Testo) DelGiorno(DateOnly giorno) => Tutti[giorno.DayNumber % Tutti.Length];
}
