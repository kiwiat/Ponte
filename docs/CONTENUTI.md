# Contenuti: mazzi, dialoghi, risorse

Tutto il materiale di studio sta in file JSON dentro `src/Ponte/`, pensati per essere scritti a mano. I test (`dotnet test`) li controllano tutti: se un file è sbagliato fallisce un test con il nome della carta, non l'app.

## Mazzi (`Mazzi/*.json`)

```json
{
  "lingua": "de",
  "nome": "Tedesco · frasi essenziali",
  "carte": [
    { "id": "de-f003", "tipo": "frase", "testo": "Ich hätte gern einen Kaffee.", "traduzione": "Vorrei un caffè.", "note": "Modo cortese per ordinare." },
    { "id": "de-p028", "testo": "das Haus", "traduzione": "la casa", "ponte": "house" }
  ]
}
```

| Campo | | |
|---|---|---|
| `id` | obbligatorio | Unico in tutti i mazzi. **Non cambiarlo** su una carta già studiata: i progressi sono legati all'id. Testo e traduzione invece si correggono quando vuoi. |
| `testo`, `traduzione` | obbligatori | Lingua studiata → italiano. Per i nomi tedeschi metti l'articolo (`das Haus`): viene colorato per genere. |
| `tipo` | | `parola` (predefinito), `frase`, `articolo`, `genere`, `verbo`. |
| `ponte` | | Somiglianza da ricordare: con l'inglese per il tedesco, con l'italiano per il francese. |
| `note` | | Mostrata dopo la risposta. Nelle carte di grammatica è **la regola**. |
| `cloze` | | Parola da nascondere nel completamento. Se manca, l'app sceglie la più lunga. Se compare più volte, vince quella con le stesse maiuscole. |
| `opzioni` | | Solo per `verbo`: le forme tra cui scegliere, risposta compresa. |

**Ordine e serie.** L'ordine nel file è l'ordine in cui arrivano le carte nuove, quindi le più frequenti vanno prima. Una serie si può dividere in più file numerati (`de-parole-1.json`, `de-parole-2.json`…): l'ordine continua da un file all'altro. Le carte nuove alternano le serie per posizione: frase 1, parola 1, frase 2…

**Id**: `de-f…` frasi, `de-p…` parole, `de-a…` articoli, `de-g…` generi, `de-v…` verbi; stessa cosa con `fr-`. Le carte create dall'interfaccia hanno id `mia-…` e stanno solo nel database.

### Carte di grammatica

```json
{ "id": "de-a020", "tipo": "articolo", "testo": "Ich fahre mit dem Zug.", "traduzione": "Vado in treno.",
  "note": "mit vuole sempre il dativo: der Zug → dem Zug.", "cloze": "dem" }

{ "id": "de-g001", "tipo": "genere", "testo": "die Zeitung", "traduzione": "il giornale",
  "note": "-ung → sempre die." }

{ "id": "de-v036", "tipo": "verbo", "testo": "Ich bin nach Berlin gefahren.", "traduzione": "Sono andato a Berlino.",
  "note": "Perfekt con sein: movimento da un luogo a un altro.", "cloze": "bin", "opzioni": ["habe", "bin", "hat", "ist"] }
```

- **`articolo`**: `cloze` obbligatorio. Se `opzioni` manca, si usa la famiglia tedesca dell'articolo giusto (`der/die/das/den/dem/des`, `ein/eine/…`, `kein/…`, oppure le contrazioni `im/am/zum/zur…`), con la maiuscola se è a inizio frase (`Grammatica.Opzioni`). Per il **francese** scrivi sempre `opzioni`, perché le famiglie si sovrappongono (`des` è indeterminativo, partitivo e contrazione).
- **`cloze` su più parole o con elisione** (`"de la"`, `"l'"` in *l'école*, `"à l'"`): se non è una parola intera, si cerca il testo all'inizio di una parola.
- **`genere`**: il testo è il nome con l'articolo; le opzioni sono `der/die/das` in tedesco e `le/la` in francese (evita i nomi con `l'`: il genere non si vede).
- **`verbo`**: `cloze` e `opzioni` obbligatori. Le opzioni sono mostrate in ordine alfabetico.
- **La regola in `note`** è la parte didattica: una riga, concreta, con l'esempio della carta.

### Scrivere tante carte senza sbagliare gli id

Conviene scrivere le carte in un file di testo, una per riga (`testo | traduzione | ponte | note | cloze | opzione1/opzione2`), e generare il JSON con uno script che numera gli id. Prima di fare commit lancia `dotnet test`: controlla i doppioni (stesso testo nella stessa lingua), i cloze e le opzioni.

## Dialoghi (`Dialoghi/*.json`)

```json
{
  "id": "de-bar", "lingua": "de", "titolo": "Al bar", "livello": "A1",
  "descrizione": "Ordina da bere e da mangiare, poi paga.",
  "battute": [
    { "partner": "Guten Morgen! Was darf es sein?", "traduzione": "Buongiorno! Cosa le porto?" },
    { "compito": "Saluta e ordina un cappuccino.", "risposta": "Guten Morgen! Ich hätte gern einen Cappuccino, bitte.",
      "traduzione": "Buongiorno! Vorrei un cappuccino, per favore.", "alternative": ["Einen Cappuccino, bitte."] }
  ]
}
```

Ogni battuta è **o** dell'altra persona (`partner`) **o** mia (`compito` in italiano + `risposta` modello, con `alternative` facoltative). La `traduzione` della risposta diventa la traduzione della carta, quando la frase viene aggiunta alle proprie. I file si rileggono a ogni apertura della pagina: non serve riavviare.

## Testi da leggere (`Letture/*.json`)

Un file per testo. Esempio ridotto:

```json
{
  "id": "de-a2-zug",
  "lingua": "de",
  "livello": "A2",
  "titolo": "Der Zug hat Verspätung",
  "descrizione": "In italiano: di cosa parla e cosa allena.",
  "paragrafi": ["Primo paragrafo…", "Secondo paragrafo…"],
  "glossario": [ { "parola": "die Verspätung", "traduzione": "il ritardo", "ponte": "spät = tardi" } ],
  "domande": [
    { "tipo": "vf", "testo": "…", "risposta": "F", "perche": "Spiegazione in italiano." },
    { "tipo": "scelta", "testo": "…", "opzioni": ["a", "b", "c"], "risposta": "b", "perche": "…" },
    { "tipo": "aperta", "testo": "…", "risposta": "Risposta modello.", "perche": "…" }
  ]
}
```

- `livello`: A1, A2, B1 o B2. Lunghezze indicative: A1 ~100 parole, A2 ~180, B1 ~250, B2 ~300.
- `domande`: di solito 6 (2 vero/falso, 3 a scelta, 1 aperta), nell'ordine del testo. Per `scelta`, `risposta` deve essere identica a una delle `opzioni` (lo controlla un test).
- Per i **classici**: `"origine": "classico"`, `autore` e `fonte` (il link alla pagina di Wikisource). Solo testi di **pubblico dominio**: niente libri o articoli moderni nel repository; quelli si portano dall'app ("Porta il tuo testo") e restano nel database personale. L'ortografia antica si può aggiornare (daß → dass), il testo no.
- Per le poesie: `"versi": true` e un `\n` tra un verso e l'altro dentro il paragrafo.

## Risorse (`Risorse/*.json`)

Un array per file:

```json
{ "lingua": "de", "livello": "A2", "tipo": "Podcast", "nome": "Slow German",
  "descrizione": "Episodi brevi letti lentamente, con trascrizioni.", "url": "https://slowgerman.com/" }
```

`livello` è `A1`, `A2`, `B1` o `B2`. Il filtro "Adatti a me" mostra il livello stimato e quello sopra. `tipo` sceglie l'icona (Podcast, YouTube, Serie, Notizie, Libro, Corso, Strumento). `url` può essere `null`, per le serie sulle piattaforme. I file accettano commenti `//`.

## Lo stato attuale

| | Tedesco | Francese |
|---|---|---|
| Frasi | 201 | 251 (di cui 45 «famiglia» e 34 «in casa») |
| Parole | 378 | 457 (di cui 32 «famiglia») |
| Grammatica | 66 articoli, 50 generi, 54 verbi | 41 articoli, 50 generi, 44 verbi |
| Dialoghi | 6 | 8 (con una telefonata e un pranzo di famiglia) |
| Testi da leggere | 6 di Ponte (A1-B2) + 2 fiabe dei Grimm | 6 di Ponte (A1-B2, 4 di famiglia) + 2 favole di La Fontaine |
| Risorse | 12 | 12 |

Le due lingue sono alla pari: il francese è "in manutenzione" solo come scelta di studio (lingua non in focus), non come contenuti.

## Aggiungere una lingua

1. `Services/Lingue.cs`: aggiungi la `Lingua` (codice, nome, bandiera, lingua "ponte").
2. `wwwroot/js/ponte.js`: aggiungi il codice in `LOCALI` (es. `es: 'es-ES'`).
3. `Lingue.Altra` oggi presuppone due lingue (una in focus, l'altra in manutenzione): con tre va trasformato in un elenco.
4. Mazzi, dialoghi e risorse con il nuovo codice.
