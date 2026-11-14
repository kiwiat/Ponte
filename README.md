# 🌉 Ponte

App personale per riattivare **tedesco** (lingua principale) e **francese** (in manutenzione) con 20-30 minuti al giorno, usando i metodi dei poliglotti: ripetizione dilazionata, frasi intere, parole più frequenti per prime, ascolto e ponti con inglese e italiano.

Stack: **.NET 10 · Blazor Server · EF Core + SQLite**. I dati stanno in un unico file, con backup automatici su Google Drive (stesso schema di LifeCore).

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
| 📚 **Risorse** | Podcast, video e serie consigliati, filtrati per il tuo livello stimato. |

Altri dettagli:

- **Tre direzioni per carta**: *riconoscimento* (lingua → italiano), *completamento* (solo frasi) e *produzione* (italiano → lingua). Ogni direzione ha i suoi ripassi. Completamento e produzione si sbloccano da soli quando il riconoscimento arriva a 7 giorni di intervallo (valore modificabile): prima si impara a capire, poi a dire.
- **Tastiera**: `spazio` gira la carta, `1`-`4` danno il voto, `A` riascolta, `Invio` controlla il completamento e poi conferma il voto suggerito.
- **Ripetizione dilazionata**: **FSRS 4.5** con i parametri standard (predefinito) oppure SM-2, a scelta nelle Impostazioni, con la ritenzione desiderata regolabile. Si può cambiare quando vuoi: le carte studiate con SM-2 passano a FSRS senza ripartire da zero. Vedi `src/Ponte/Services/Srs.cs`.
- **Statistiche**: livello stimato per lingua, ritenzione degli ultimi 30 giorni, calendario degli ultimi 4 mesi, tempo per attività, ripassi previsti, carte più difficili.
- **Audio**: usa la sintesi vocale del sistema. Sul Mac conviene scaricare una voce tedesca e una francese "Migliorata" o "Premium" da *Impostazioni di Sistema → Accessibilità → Contenuto letto ad alta voce → Voce di sistema → Gestisci voci*. Per registrarti il browser chiede il permesso del microfono.
- **Genere dei nomi tedeschi**: der in blu, die in rosso, das in verde.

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

Oggi ci sono 579 carte di tedesco (201 frasi, 378 parole) e 401 di francese (122 frasi, 279 parole).

Anche **dialoghi** (`src/Ponte/Dialoghi/*.json`) e **risorse** (`src/Ponte/Risorse/*.json`) sono file JSON da modificare a mano.

Le carte create dalla pagina **Carte** stanno solo nel database e arrivano prima delle altre nuove.

## Dati e backup

| Cosa | Dove |
|---|---|
| Database | `dati/ponte.db` (escluso da git) |
| Backup locali | `dati/backup/`, ultimi 14 |
| Copia su Drive | `Il mio Drive/PonteBackup/`, ultimi 30 (Google Drive per desktop) |

Mentre l'app è aperta parte da sola un backup al giorno, e se ne può fare uno a mano da **Impostazioni**. Prima di ogni aggiornamento della struttura del database se ne fa uno in automatico (`…_prima-aggiornamento.db`). Ogni backup è una copia coerente (`VACUUM INTO`) che passa un controllo di integrità prima di prendere il nome definitivo.

I percorsi si cambiano in `src/Ponte/appsettings.json`:

```json
"Ponte": {
  "CartellaDati": "/percorso/dati",
  "CartellaCloud": "/percorso/cartella/sincronizzata"
}
```

**Ripristino**: chiudi l'app, copia il backup scelto sopra `dati/ponte.db` (tieni da parte quello vecchio), poi riavvia.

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

Idee per dopo: altri mazzi tematici, tarare i parametri FSRS sulla tua storia di ripassi, conversazione libera con un modello linguistico.
