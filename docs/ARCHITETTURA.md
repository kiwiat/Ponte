# Architettura di Ponte

Ponte è un'app **personale e locale** per studiare le lingue: un solo utente, un solo database SQLite, nessun login. Gira come server Blazor sul proprio computer e si usa dal browser (anche dal telefono, via Tailscale: vedi il README).

- **Stack**: .NET 10, Blazor Web App in modalità *Interactive Server* (senza prerendering), EF Core + SQLite, un modulo JavaScript per voce, microfono e tastiera.
- **Lingua del codice**: italiano (classi, metodi, commenti), come i progetti fratelli (LifeCore). I commenti spiegano il *perché*, non il *cosa*.
- **Nessuna dipendenza esterna** a parte EF Core: niente librerie UI, CSS scritto a mano, grafici in CSS.

## Mappa del repository

```
Ponte.slnx
src/Ponte/
├── Program.cs                 avvio: servizi, migrazioni, import dei mazzi
├── Data/
│   ├── Modelli.cs             entità (Carta, StatoCarta, Ripasso, Impostazioni…)
│   ├── PonteDb.cs             DbContext
│   └── Migrazioni/            migrazioni EF Core
├── Services/
│   ├── StudioService.cs       sessioni, valutazioni, statistiche, carte
│   ├── Srs.cs                 algoritmi di ripasso: FSRS 4.5 e SM-2
│   ├── Completamento.cs       frasi bucate, confronto delle risposte, somiglianza
│   ├── Grammatica.cs          opzioni delle carte a scelta (articoli, generi, verbi; DE e FR)
│   ├── ImportMazzi.cs         lettura dei mazzi JSON e aggiornamento delle carte
│   ├── Contenuti.cs           risorse e dialoghi (JSON letti a ogni richiesta)
│   ├── EserciziInCorso.cs     esercizi lasciati a metà (si riprendono)
│   ├── SessioniIA.cs          prompt per l'IA esterna e lettura del resoconto
│   ├── Letture.cs             testi da leggere: correzione, frasi, prompt e lettura del quiz dell'IA
│   ├── BackupService.cs       backup, sincronizzazione tra computer, ripristino
│   ├── Backup/                destinazioni (cartella, rclone), impronta, manifest
│   ├── Percorsi.cs            cartelle di dati, backup, mazzi; rilevamento di Drive
│   ├── Lingue.cs, Consigli.cs
├── Components/
│   ├── App.razor              <head>, tema senza lampi, render mode
│   ├── Layout/                MainLayout, SelettoreTema
│   ├── Pages/                 una pagina per attività (Sessione, Shadowing, PaginaIA…)
│   └── Shared/                TestoCarta, Grafico, GestioneBackup
├── Mazzi/*.json               carte (vedi CONTENUTI.md)
├── Dialoghi/*.json            conversazioni a turni
├── Letture/*.json             testi da leggere con glossario e domande
├── Risorse/*.json             risorse consigliate per livello
└── wwwroot/
    ├── app.css                stile + palette "Classico" chiara/scura
    ├── temi.css               palette Vetro, Aurora, Sabbia (stile LifeCore)
    └── js/ponte.js            voce, microfono, riconoscimento, tastiera, appunti
tests/Ponte.Tests/             xUnit: algoritmi, sessioni, contenuti, backup
dati/                          database e backup locali (fuori da git)
```

## Come gira

```mermaid
flowchart LR
    B[Browser] <-- SignalR --> P[Pagine Razor<br/>Interactive Server]
    P --> S[Servizi singleton]
    S --> F[IDbContextFactory&lt;PonteDb&gt;]
    F --> DB[(dati/ponte.db)]
    P -. JS interop .-> J[ponte.js<br/>voce, microfono, tasti]
    BS[BackupService] --> D{{Destinazione}}
    D --> G[Google Drive<br/>per desktop]
    D --> R[rclone<br/>remote:PonteBackup]
    D --> C[Cartella scelta]
```

- **Servizi singleton + `IDbContextFactory`**: ogni operazione apre e chiude il suo `DbContext`. Niente stato condiviso tra circuiti, niente context di lunga durata.
- **Niente prerendering** (`InteractiveServerRenderMode(prerender: false)` in `App.razor`): ogni pagina legge il database una volta sola.
- **All'avvio** (`Program.cs`): backup di sicurezza se ci sono migrazioni da applicare, poi `Migrate()`, poi import dei mazzi JSON. Si possono modificare i mazzi e riavviare senza perdere i progressi.
- **`TimeProvider`** ovunque serva l'ora: nei test si usa un orologio finto (`OrologioFinto`).
- **Cultura it-IT** impostata in `Program.cs` (date e numeri in italiano).

## Modello dati

```mermaid
erDiagram
    Carta ||--o{ StatoCarta : "uno per direzione"
    Carta {
        string Id PK "es. de-f001, mia-…"
        string Lingua "de | fr"
        string Testo
        string Traduzione
        TipoCarta Tipo "Parola, Frase, Articolo, Genere, Verbo"
        string Ponte "somiglianza EN/IT"
        string Cloze "parola da nascondere"
        string Opzioni "scelte, separate da |"
        bool DaUtente
        int Ordine "posizione per frequenza"
    }
    StatoCarta {
        string CartaId PK
        Direzione Direzione PK
        double Stabilita "FSRS"
        double Difficolta "FSRS"
        double Facilita "SM-2"
        int Intervallo
        date Scadenza
    }
    Ripasso { int Id PK }
    GiornoStudio { date Data PK }
    EsercizioInCorso { string Tipo PK }
    SessioneIA { int Id PK }
    Impostazioni { int Id PK "sempre 1" }
```

- **Una carta, più direzioni** (`Direzione`): `Riconoscimento` (lingua → italiano), `Completamento` (frase con una parola da scrivere), `Ascolto` (solo audio), `Produzione` (italiano → lingua), `Grammatica` (scelta tra opzioni). Ogni direzione ha il suo `StatoCarta`, quindi le sue scadenze.
- **Sblocco progressivo** (`StudioService.ProssimaDirezioneAttiva`): quando il riconoscimento arriva a `GiorniPerProduzione` (7 di base), le frasi passano a completamento, poi ascolto, e infine, con il completamento solido, produzione. Le parole passano direttamente alla produzione. Le carte di grammatica hanno solo la direzione `Grammatica`.
- **`Ripasso`** è lo storico di tutte le risposte (statistiche, ritenzione, impronta dei backup). **`GiornoStudio`** tiene la sessione completata (serie 🔥) e i secondi per attività.
- Le carte dei mazzi sono **dati derivati**: si riscrivono a ogni avvio dai JSON. I dati "veri" dell'utente sono stati, ripassi, giorni, carte proprie (`DaUtente`), sessioni IA e impostazioni.

## Il ciclo di studio

1. `StudioService.CostruisciSessioneAsync(modo)` compone la coda. Nella sessione del giorno: ripassi in scadenza della lingua attiva con le carte nuove intercalate (una ogni tre), poi le nuove di grammatica, poi le nuove "attive" (produzione, completamento, ascolto), poi il ripasso leggero dell'altra lingua. Ogni gruppo ha la sua quota giornaliera in `Impostazioni`.
2. `Sessione.razor` mostra una carta alla volta. La UI dipende dalla direzione: frase bucata con campo di testo, scelta tra opzioni, solo audio…
3. `StudioService.ValutaAsync` usa `Pianificatore.Pianifica` (FSRS o SM-2) per calcolare il nuovo stato e registra il `Ripasso`. "Di nuovo" rimette la carta tre posizioni più avanti nella coda.
4. La coda viene salvata in `EserciziInCorso` dopo ogni risposta: uscendo e tornando si riprende da lì (vale per il giorno corrente).

### FSRS

`Srs.cs` implementa **FSRS 4.5** con i 17 parametri predefiniti. La probabilità di ricordare dopo *t* giorni è `R = (1 + F·t/S)^-0,5`, e l'intervallo è il punto in cui R scende alla ritenzione desiderata (0,90 di base). Le carte studiate con SM-2 passano a FSRS stimando S dall'intervallo e D dalla facilità (`Fsrs.StatoAttuale`). `Pianificatore.Anteprima` garantisce intervalli crescenti sui quattro pulsanti, come in Anki.

## Sessione con l'IA

Conversazioni con un'IA esterna **senza API**: niente chiavi né costi, si usa l'abbonamento dell'utente e il copia-incolla (`Services/SessioniIA.cs`, `Pages/PaginaIA.razor`).

```mermaid
sequenceDiagram
    participant U as Utente
    participant P as Ponte
    participant C as Claude (chat)
    U->>P: tipo, scena, durata, voce/scritto
    P->>P: ProfiloAsync (livello, carte in studio, difficili, errori dell'ultima volta)
    P->>U: prompt (copiato negli appunti), stato "ia" in EserciziInCorso
    U->>C: incolla il prompt, conversa, "FINE"
    C->>U: resoconto === PONTE REPORT ===
    U->>P: incolla il resoconto
    P->>P: LeggiResoconto, l'utente sceglie le voci, SalvaAsync
    P->>P: carte DaUtente, minuti di conversazione, SessioneIA nello storico
```

- **Prompt** (`SessioniIA.Prompt`): profilo dello studente, scena, regole di conversazione (risposte brevi, una domanda alla volta, correzioni implicite, "aiuto" in italiano) e il **formato del resoconto** da restituire, delimitato da `=== PONTE REPORT ===` / `=== FINE REPORT ===`, con le sezioni `ERRORI`, `FRASI`, `PAROLE`, `DA MIGLIORARE`. Il limite di 8 voci per tipo sta nel prompt.
- **Lettura** (`SessioniIA.LeggiResoconto`): tollerante a grassetti e backtick del markdown, punti elenco `-`, `•`, `*` o numerati, campi degli errori con o senza etichette (`detto: … | corretto: …`, oppure in ordine), testo prima e dopo il resoconto, segnaposti `<…>` del modello ignorati. I test (`SessioniIATests`) coprono i casi tipici.
- **Salvataggio** (`SalvaAsync`): crea le carte scelte con `AggiungiCartaAsync`, saltando quelle che esistono già. Gli errori diventano frasi con la versione corretta e, in nota, l'errore e la regola. Aggiunge i minuti a `GiornoStudio.SecondiConversazione` e registra una `SessioneIA` con il resoconto grezzo, da cui il prompt successivo rilegge gli errori.
- **In corso**: tra prompt e resoconto la sessione è in `EserciziInCorso` (tipo `ia`), quindi la home la mostra come da finire.

## Lettura

Testi interi con domande di comprensione (`Services/Letture.cs`, pagine `PaginaLettura`, `LeggiTesto`, `NuovaLettura`).

- **Da dove arrivano**: i JSON in `Letture/` (`origine` "ponte" o "classico", letti a ogni richiesta da `Contenuti`) e i testi tuoi nella tabella `TestiTuoi`, che tiene la `Lettura` intera serializzata in JSON. `Letture.TutteAsync` li unisce.
- **Lettura a voce**: ogni paragrafo è diviso in frasi (`Letture.Frasi`; per le poesie, `versi: true`, una riga per verso) e la voce le legge una alla volta evidenziandole. La registrazione riusa le funzioni dello shadowing in `ponte.js`; con il riconoscimento attivo, `Letture.NonSentite` sottolinea le parole che non sono state riconosciute.
- **Correzione** (`Letture.Giusta`): vero/falso e scelta sono esatti; per la domanda aperta vale la somiglianza con la risposta modello (`Completamento.Somiglianza` ≥ 50) finché l'utente non decide da sé "ci ero / non ci ero".
- **Ripresa**: le risposte a metà stanno in `EserciziInCorso` (tipo `lettura`), il prompt preparato e non ancora usato in `lettura-ia`. A fine lettura una riga in `LettureFatte` (giuste, domande, secondi): da lì "letto N volte · migliore X/6".
- **Testi tuoi con l'IA**: stesso schema della sessione con l'IA. `Letture.Prompt` chiede un blocco tra `=== PONTE QUIZ ===` e `=== FINE QUIZ ===` con `LINGUA`, `TITOLO`, `LIVELLO`, `TESTO:` (solo se l'IA scrive il testo), `GLOSSARIO:` e `DOMANDE:` (righe `V/F:`, `SCELTA:` con `*` sull'opzione giusta, `APERTA:`, ognuna con `| perché:`). `Letture.LeggiQuiz` è tollerante (markdown, elenchi numerati, testo fuori dal blocco, V/F scritto in più lingue) e conta le righe scartate.
- **Impronta del backup**: `TestiTuoi` e `LettureFatte` entrano nell'impronta solo se hanno righe, così i database esistenti non risultano "da salvare" dopo l'aggiornamento.

## Interfaccia

- **Pagine** in `Components/Pages`, una per attività. La grammatica ha una pagina per lingua e sezione (`/grammatica/de`, `/grammatica/fr`, `/verbi/de`, `/verbi/fr`, unite da `SchedeGrammatica`); `/grammatica` e `/verbi` portano alla lingua in focus. La modalità `sessione?modo=grammatica&tema=verbi&lingua=fr` allena una parte precisa. Il codice delle pagine resta sottile: la logica sta nei servizi, così si può testare.
- **Tastiera**: `ponte.js` intercetta i tasti (non nei campi di testo) e chiama il metodo `[JSInvokable] Tasto` della pagina.
- **Voce e microfono**: Web Speech API per la sintesi, `MediaRecorder` per la registrazione (resta nel browser), `SpeechRecognition` facoltativo e spento di default (in Chrome l'audio va a Google).
- **Temi**: due attributi su `<html>`, `data-bs-theme` (chiaro/scuro) e `data-palette`. Uno script in `<head>` li applica prima del rendering. I colori sono variabili CSS (`--primario`, `--scheda`…): `app.css` definisce Classico, `temi.css` le altre palette e l'effetto vetro.

## Test

```bash
dotnet test
```

- SQLite **in memoria** con le migrazioni vere (`DbDiProva`) per servizi e sessioni.
- File **veri in una cartella temporanea** per backup e ripristino (`BackupServiceTests`).
- I **contenuti del repo** sono controllati dai test: JSON validi, nessun testo doppio, cloze presenti, opzioni corrette, dialoghi completi. Un mazzo rotto fa fallire la build dei test, non l'app dell'utente.

## Scelte da sapere

- **Niente autenticazione**: chi raggiunge la porta controlla tutto. Va bene su `localhost` o in una tailnet; non va esposto su internet.
- **Il database non va in git** (`dati/` è in `.gitignore`). Per passare i dati da un computer all'altro si usano i backup: vedi [BACKUP.md](BACKUP.md).
- **Le migrazioni** si creano con `dotnet ef migrations add Nome -o Data/Migrazioni` dentro `src/Ponte`. Per le colonne nuove di `Impostazioni`, correggi a mano il `defaultValue` nella migrazione con il valore del modello: la riga esistente lo prende da lì.
