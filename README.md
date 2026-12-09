# 🌉 Ponte

**🇬🇧 [English summary below](#english)**

App personale per riattivare **tedesco** (lingua principale) e **francese** (in manutenzione) con 20-30 minuti al giorno, usando i metodi dei poliglotti: ripetizione dilazionata, frasi intere, parole più frequenti per prime, ascolto e ponti con inglese e italiano.

Stack: **.NET 10 · Blazor Server · EF Core + SQLite**. I dati stanno in un unico file, con backup automatici su Google Drive (stesso schema di LifeCore).

## Documentazione

- **[docs/GUIDA.md](docs/GUIDA.md): guida per chi studia** (niente programmazione): la routine, le carte, ogni sezione, statistiche, backup, domande frequenti.
- [docs/ARCHITETTURA.md](docs/ARCHITETTURA.md): struttura del codice, modello dati, ciclo di studio, FSRS, temi, test.
- [docs/CONTENUTI.md](docs/CONTENUTI.md): formato di mazzi, carte di grammatica, dialoghi e risorse; come aggiungere una lingua.
- [docs/BACKUP.md](docs/BACKUP.md): destinazioni (Drive, rclone, cartella), sincronizzazione tra computer, ripristino.
- [CONTRIBUTING.md](CONTRIBUTING.md): come lavorare sul progetto.

## Avvio

Requisiti: [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
dotnet run --project src/Ponte --launch-profile http
```

Poi apri <http://localhost:5089>. Al primo avvio l'app crea il database in `dati/ponte.db` e carica i mazzi.

Test:

```bash
dotnet test
```

### Su Linux

1. **.NET 10**: con il pacchetto della distribuzione, se c'è (es. `sudo apt install dotnet-sdk-10.0`), oppure con lo script ufficiale di Microsoft:

   ```bash
   curl -sSL https://dot.net/v1/dotnet-install.sh | bash -s -- --channel 10.0
   echo 'export PATH="$HOME/.dotnet:$PATH"' >> ~/.bashrc && source ~/.bashrc
   ```

2. **Avvio**: `dotnet run --project src/Ponte --launch-profile http`. Il browser si apre da solo; se no, vai su <http://localhost:5089>.
3. **Voce**: la lettura ad alta voce usa le voci del browser.
   - **Chrome** (non Chromium) ha le voci Google tedesca e francese: sono le migliori.
   - Firefox e Chromium usano speech-dispatcher, con voci molto robotiche (`sudo apt install speech-dispatcher espeak-ng`).

   Prova la voce da Impostazioni → «Prova la voce».
4. **Backup su Google Drive con rclone**: `sudo apt install rclone`, poi `rclone config` → `n` (nuovo remote) → nome `gdrive` → tipo `drive` → login nel browser. Al prossimo controllo, in Impostazioni → Database e backup deve comparire «rclone · gdrive:PonteBackup». Senza rclone puoi scegliere una cartella (disco esterno, NAS…).
5. **Microfono** (shadowing): il browser lo chiede la prima volta. Su `localhost` funziona senza HTTPS.

## Come funziona

La pagina **Oggi** mostra la routine del giorno (carte, shadowing, conversazione), ti suggerisce cosa fare adesso in base a quello che manca, e ti lascia scegliere l'attività.

| Attività | Cosa fa |
|---|---|
| 📅 **Sessione del giorno** | Ripassi in scadenza con 10 carte nuove intercalate, nuove carte di produzione, ripasso leggero dell'altra lingua. Completarla fa salire la serie 🔥. |
| 🔁 **Solo ripasso** | Solo le carte in scadenza, per i giorni con poco tempo. |
| ✨ **Altre carte nuove** | Un blocco extra di carte nuove oltre il limite del giorno. |
| 🗣️ **Produzione** | Dall'italiano alla lingua (lo dici ad alta voce) e frasi da completare scrivendo la parola mancante. |
| 🎧 **Shadowing** | Ascolta e ripeti come un'eco; modalità guidata, registrazione, confronto con l'originale e riconoscimento vocale (se il browser lo offre). |
| 💬 **Conversazione** | Dialoghi a turni da situazioni reali: rispondi ad alta voce seguendo il compito in italiano, confronta con la risposta modello e salva le frasi difficili tra le tue carte. |
| 🤖 **Sessione con l'IA** | Conversazione libera con Claude (o un'altra IA) usando il tuo abbonamento, senza API: Ponte prepara un prompt con livello, parole che stai imparando, carte difficili ed errori dell'ultima volta; alla fine incolli il resoconto e Ponte crea le carte da errori, frasi e parole. Finché non lo incolli la sessione resta in corso. |
| 🔁 **Verbi** | Tedesco: presente, cambio vocalico, modali, separabili, Perfekt con haben/sein, participio, posizione del verbo. Francese: presente, être/avoir/aller/faire, passé composé con être o avoir e accordo, riflessivi, negazioni, futur proche. Carte a scelta con la regola. |
| 📏 **Articoli e genere** | Per tedesco (casi, preposizioni, der/die/das) e francese (partitivi, negazione, contrazioni, le/la): tabelle e trucchi, più carte "scegli l'articolo" e "indovina il genere" con la regola dopo ogni risposta. 5 nuove al giorno entrano anche nella sessione del giorno della lingua in focus. |
| 📖 **Lettura** | Testi interi dall'A1 al B2 con glossario e domande di comprensione (vero/falso, scelta, aperta) e il perché di ogni risposta. Leggi, ascolti con la frase evidenziata o leggi a voce alta paragrafo per paragrafo. Testi scritti per Ponte, classici di pubblico dominio (Grimm, La Fontaine) e **testi tuoi**: incolli un articolo, o ti fai scrivere un testo dall'IA, e il quiz lo prepara la tua IA con il copia e incolla. |
| 📚 **Risorse** | Podcast, video e serie consigliati, filtrati per il tuo livello stimato. |

**Un esercizio iniziato va finito.** Sessione di carte, shadowing e dialoghi salvano nel database dove sei arrivato (coda delle carte, frase e tempo, battuta). Se esci a metà l'app chiede conferma, la home li mostra come "⏳ in corso" con il pulsante per riprenderli, e risultano fatti solo quando li completi. Se apri un'altra sessione mentre una è a metà, ti propone di finire prima quella. Gli esercizi lasciati a metà valgono per il giorno in cui li hai iniziati.

Altri dettagli:

- **Quattro direzioni per carta**: *riconoscimento* (lingua → italiano), *completamento* e *solo ascolto* (solo frasi) e *produzione* (italiano → lingua). Ogni direzione ha i suoi ripassi. Si sbloccano da sole quando il riconoscimento arriva a 7 giorni di intervallo (valore modificabile): per le frasi prima il completamento, poi l'ascolto, poi la produzione. Prima si impara a capire, poi a dire.
- **Tastiera**: `spazio` gira la carta, `1`-`4` danno il voto, `A` riascolta, `Invio` controlla il completamento e poi conferma il voto suggerito. Nelle carte di grammatica `1`-`6` scelgono l'articolo.
- **Riconoscimento vocale** (facoltativo, spento di default): è quello del browser, quindi in Chrome l'audio va ai server di Google e in Safari alla dettatura Apple. Registrazione e confronto restano invece sul computer.
- **Ripetizione dilazionata**: **FSRS 4.5** con i parametri standard (predefinito) oppure SM-2, a scelta nelle Impostazioni, con la ritenzione desiderata regolabile. Si può cambiare quando vuoi: le carte studiate con SM-2 passano a FSRS senza ripartire da zero. Vedi `src/Ponte/Services/Srs.cs`.
- **Statistiche**: livello stimato per lingua, ritenzione degli ultimi 30 giorni, calendario degli ultimi 4 mesi, tempo per attività, ripassi previsti, carte più difficili.
- **Audio**: usa la sintesi vocale del sistema. Sul Mac conviene scaricare una voce tedesca e una francese "Migliorata" o "Premium" da *Impostazioni di Sistema → Accessibilità → Contenuto letto ad alta voce → Voce di sistema → Gestisci voci*. Per registrarti il browser chiede il permesso del microfono.
- **Genere dei nomi tedeschi**: der in blu, die in rosso, das in verde.
- **Temi**, gli stessi di GestioneSpese: 🌙/☀️ per chiaro/scuro (di base segue il sistema) e 🎨 per la palette, *Classico*, *Vetro*, *Aurora* o *Sabbia*. La scelta resta nel browser; i colori sono in `wwwroot/app.css` (Classico) e `wwwroot/temi.css` (gli altri).

## Mazzi

I mazzi sono file JSON in `src/Ponte/Mazzi/` e si modificano a mano. A ogni avvio vengono riletti, e i progressi restano perché ogni carta è identificata dal suo `id`.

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

- `id`: unico in tutti i mazzi; **non cambiarlo** se la carta è già stata studiata.
- `tipo`: `frase` oppure `parola` (predefinito).
- `ponte`, `note` e `cloze` (la parola da nascondere nel completamento; se manca, l'app sceglie la più lunga): facoltativi.
- L'ordine nel file è l'ordine in cui arrivano le carte nuove: metti prima le più frequenti.
- Una serie si può dividere in più file numerati (`de-parole-1.json`, `de-parole-2.json`…): l'ordine continua da un file all'altro, e le carte nuove alternano le serie (una frase, una parola…).
- Per aggiungere un mazzo basta creare un nuovo file `.json` nella cartella.

Oggi ci sono 579 carte di vocabolario tedesco (201 frasi, 378 parole) e 708 di francese (251 frasi, 457 parole, compresi il pacchetto «famiglia», con affetto, parenti, telefonate e pranzi in famiglia, e il pacchetto «in casa», con faccende, cucina, serate e frasi per dire che stai imparando), più la grammatica: 170 carte per il tedesco (66 articoli, 50 generi, 54 verbi) e 135 per il francese (41 articoli, 50 generi, 44 verbi). Nelle carte `articolo` il campo `cloze` (l'articolo da scegliere) è obbligatorio e `note` contiene la regola; nelle carte `genere` il testo è il nome con l'articolo ("die Zeitung"); nelle carte `verbo` servono `cloze` e `opzioni` (le forme tra cui scegliere, risposta compresa).

Anche **dialoghi** (`src/Ponte/Dialoghi/*.json`), **testi da leggere** (`src/Ponte/Letture/*.json`) e **risorse** (`src/Ponte/Risorse/*.json`) sono file JSON da modificare a mano.

Le carte create dalla pagina **Carte** stanno solo nel database e arrivano prima delle altre nuove.

## Dati e backup

Il sistema è ricalcato sulla Gestione Database di LifeCore.

| Cosa | Dove |
|---|---|
| Database | `dati/ponte.db` (escluso da git) |
| Backup locali | `dati/backup/`, ultimi 14 |
| Copia fuori dal computer | dipende dalla modalità (sotto), ultimi 30 **per computer** |
| Ultimo allineamento di questo computer | `dati/sincronizzazione.json` |

**Dove vanno i backup** (Impostazioni → Database e backup):

- **Automatica**, nell'ordine:
  1. `Ponte:CartellaCloud` in appsettings.json, se c'è;
  2. Google Drive per desktop (`Il mio Drive/PonteBackup`);
  3. `~/GoogleDrive/PonteBackup`, se esiste già (cartella sincronizzata da rclone);
  4. **rclone usato direttamente**: con un remote Google Drive configurato (`rclone config`, tipo `drive`), dopo ogni backup Ponte lancia `rclone copyto` verso `remote:PonteBackup`. Niente timer né cartelle sincronizzate.
- **Cartella scelta**: qualunque cartella (disco esterno, iCloud Drive, Dropbox, NAS). Ponte propone quelle che trova, controlla di poterci scrivere e da lì in poi usa sempre quella.
- **Solo locale**: nessuna copia fuori (sconsigliato).

Se non trova niente, la pagina spiega cosa installare e configurare per il sistema in uso (Google Drive per desktop sul Mac, `sudo apt install rclone` e `rclone config` su Linux) e propone di scegliere una cartella.

**Ogni backup** è una copia coerente (`VACUUM INTO`) verificata con `PRAGMA integrity_check`, che prende il nome definitivo solo dopo la verifica. Il nome contiene il computer (`ponte_Neo_2026-11-14_101500.db`) e accanto c'è un **manifest** (`.manifest.json`) con computer, sistema e un'impronta dei progressi: righe e firma di ripassi, stati delle carte, giorni, carte tue e sessioni con l'IA. Non contiene dati, solo numeri.

**Più computer** (ad esempio Mac e Linux): confrontando i progressi di questo computer con l'ultimo backup fuori e con l'ultimo allineamento, Ponte sa se:
- sei **allineato**;
- hai **progressi da salvare**;
- su un altro computer hai **studiato dopo** e va ripristinato quel backup;
- c'è un **conflitto**.

Negli ultimi due casi la home avvisa e il backup automatico si ferma finché non scegli. Un computer appena installato propone da solo di ripristinare l'ultimo backup.

**Backup automatico**: all'avvio e poi ogni ora. Uno al giorno di sicuro, più uno ogni ora se ci sono progressi nuovi, così l'altro computer trova sempre i dati aggiornati. Prima di ogni aggiornamento della struttura del database se ne fa uno di sicurezza in locale.

Dettagli completi, con un esempio a due computer e i problemi frequenti, in [docs/BACKUP.md](docs/BACKUP.md).

**Ripristino**: dall'elenco dei backup (locali o fuori dal computer) premi **Ripristina**. Ponte verifica il file, salva lo stato attuale in un backup di sicurezza (`…_prima-del-ripristino.db`), ripristina a caldo, aggiorna lo schema se il backup viene da una versione vecchia e ricarica la pagina.

## Dal cellulare (facoltativo)

L'app gira sul Mac, quindi il Mac dev'essere acceso.

- **Stessa rete Wi-Fi**: avvia con `dotnet run --project src/Ponte --urls http://0.0.0.0:5089` e apri `http://<ip-del-mac>:5089` dal telefono.
- **Fuori casa**: installa [Tailscale](https://tailscale.com) sul Mac e sul telefono e usa l'indirizzo Tailscale del Mac.

## Tappe

1. ✅ **Versione minima**: flashcard, sessione del giorno, mazzi iniziali, audio, lingua attiva, statistiche, carte personali, backup.
2. ✅ **Mazzi grandi e produzione**: ~1000 carte in tutto, completamento e produzione italiano → lingua sbloccati in automatico.
3. ✅ **Shadowing**: modalità guidata, registrazione, confronto e riconoscimento vocale, 5 minuti nella routine.
4. ✅ **FSRS** e statistiche più ricche (livello stimato, ritenzione, calendario, tempo per attività).
5. ✅ **Risorse** per livello e **conversazione simulata** a turni.
6. ✅ **Grammatica tedesca** (articoli, casi, genere) ed **esercizi che si riprendono** da dove li hai lasciati.
7. ✅ **Sessione con l'IA** tramite copia e incolla, **verbi tedeschi** e carte di **solo ascolto**.
8. ✅ **Francese alla pari del tedesco**: grammatica (articoli, genere, verbi), mazzi più grandi, 6 dialoghi.
9. ✅ **Lettura**: testi per livello con domande di comprensione, lettura a voce alta, classici e testi tuoi con il quiz dell'IA.

Idee per dopo: altri mazzi tematici, tarare i parametri FSRS sulla tua storia di ripassi.

## English

**Ponte** ("bridge") is a personal app I built to bring my **German** and **French** back to life in 20–30 minutes
a day, using the methods polyglots swear by: spaced repetition, whole sentences, most frequent words first,
listening and "bridges" through English and Italian. The code and docs are in Italian.

**Stack:** .NET 10 · Blazor Web App (Interactive Server) · EF Core + SQLite · a small JavaScript module for
speech, microphone and keyboard.

**Highlights**

- Spaced repetition with **FSRS 4.5** (and SM-2), a daily session that mixes reviews and new cards, streaks
  and statistics (estimated level, retention, calendar, time per activity).
- Production, **shadowing** with recording and speech recognition, turn-based conversations from real
  situations, German and French grammar drills, graded reading with comprehension questions
  (including public-domain classics by La Fontaine and the Brothers Grimm).
- Sessions with an external AI through copy-and-paste prompts: no API keys, nothing leaves the computer
  unless you paste it.
- Local-first: one SQLite file with automatic backups to Google Drive, rclone or any folder.
- **xUnit tests** for the algorithms, sessions, content and backups.

**How it is built:** developed with **Claude Code**, with me owning the design, the decisions and the review.

**Run it:** `dotnet run --project src/Ponte --launch-profile http`, then open <http://localhost:5089>.

## License

[MIT](LICENSE)
