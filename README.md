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

- **Oggi**: scegli la lingua in focus e avvia la sessione del giorno. Il programma è fatto di ripassi delle carte in scadenza, carte nuove (10 al giorno, intercalate ai ripassi) e un ripasso leggero dell'altra lingua (al massimo 10 carte). Se completi la sessione, la serie di giorni consecutivi 🔥 sale di uno.
- **Sessione**: leggi la frase ad alta voce, gira la carta (`spazio`) e dai un voto (`1` Di nuovo, `2` Difficile, `3` Bene, `4` Facile). `A` riascolta la frase. Le carte sbagliate tornano poco dopo nella stessa sessione.
- **Ripetizione dilazionata**: variante di SM-2 (come Anki), vedi `src/Ponte/Services/Srs.cs`. Ogni bottone mostra fra quanto rivedrai la carta.
- **Audio**: usa la sintesi vocale del sistema. Sul Mac conviene scaricare una voce tedesca e una francese "Migliorata" o "Premium" da *Impostazioni di Sistema → Accessibilità → Contenuto letto ad alta voce → Voce di sistema → Gestisci voci*.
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
- `ponte` e `note`: facoltativi.
- L'ordine nel file è l'ordine in cui arrivano le carte nuove: metti prima le più frequenti.
- Per aggiungere un mazzo basta creare un nuovo file `.json` nella cartella.

Le carte create dalla pagina **Carte** stanno solo nel database e arrivano prima delle altre nuove.

## Dati e backup

| Cosa | Dove |
|---|---|
| Database | `dati/ponte.db` (escluso da git) |
| Backup locali | `dati/backup/`, ultimi 14 |
| Copia su Drive | `Il mio Drive/PonteBackup/`, ultimi 30 (Google Drive per desktop) |

Mentre l'app è aperta parte da sola un backup al giorno, e se ne può fare uno a mano da **Impostazioni**. Ogni backup è una copia coerente (`VACUUM INTO`) che passa un controllo di integrità prima di prendere il nome definitivo.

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

1. ✅ **Versione minima**: flashcard SM-2, sessione del giorno, mazzi iniziali, audio, lingua attiva, statistiche, carte personali, backup.
2. **Mazzi completi**: circa 1000 voci per lingua, carte a completamento (cloze) e carte IT → lingua per allenare la produzione.
3. **Shadowing**: 5 minuti guidati (ascolta, ripeti, registrati e confronta).
4. **FSRS** al posto di SM-2, statistiche più ricche.
5. **Extra**: risorse consigliate per livello, conversazione simulata.
