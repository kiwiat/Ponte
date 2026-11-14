# Backup e sincronizzazione tra computer

Il sistema riprende quello della Gestione Database di LifeCore, adattato a SQLite e a un uso con più computer (ad esempio due Linux, o un Mac e un Linux), **sempre della stessa persona**.

> ⚠️ Ognuno usa il **proprio** Google Drive (o la propria cartella). Due persone che puntano alla stessa cartella `PonteBackup` vedrebbero i progressi dell'altro come "un altro computer più avanti", e il ripristino li mescolerebbe.

## File

| Dove | Cosa |
|---|---|
| `dati/ponte.db` | il database |
| `dati/backup/ponte_<computer>_<data>_<ora>[_<nota>].db` | backup locali (ultimi 14) |
| `dati/backup/….manifest.json` | manifest di ciascun backup |
| `dati/sincronizzazione.json` | ultimo allineamento di **questo** computer |
| `<destinazione>/PonteBackup/` | copie fuori dal computer (ultime 30 **per computer**) |

Il **manifest** contiene computer, sistema, origine (`app`, `automatico`), data e l'**impronta** dei progressi (`ImprontaDati`): numero di righe e una firma SHA-256 di stati delle carte, risposte, giorni, carte proprie e sessioni IA. Non contiene dati. Le carte dei mazzi sono escluse, perché cambiano con gli aggiornamenti dell'app e non con lo studio.

## Destinazioni

Scelte in Impostazioni → Database e backup (`Impostazioni.ModoBackup`):

| Modalità | Cosa usa |
|---|---|
| `auto` | nell'ordine: `Ponte:CartellaCloud` in appsettings.json → Google Drive per desktop (`~/Library/CloudStorage/GoogleDrive-*/Il mio Drive/PonteBackup`) → `~/GoogleDrive/PonteBackup` se esiste → **rclone**, primo remote di tipo `drive` (o quello scelto) |
| `cartella` | la cartella scelta (`CartellaBackupScelta`): disco esterno, iCloud, Dropbox, NAS montato… |
| `locale` | nessuna copia fuori dal computer |

Con **rclone** Ponte lancia direttamente `rclone copyto <file> <remote>:PonteBackup/<nome>` (e `lsjson`, `cat`, `deletefile` per elenco, manifest e rotazione). Non servono cartelle sincronizzate né timer di systemd. Ponte cerca il programma nel `PATH` e in `/usr/bin`, `/usr/local/bin`, `/opt/homebrew/bin`, `/snap/bin`, `~/.local/bin`.

Configurazione su Linux:

```bash
sudo apt install rclone
rclone config          # n → nome "gdrive" → tipo "drive" → login nel browser
rclone lsd gdrive:     # prova: elenca le cartelle del Drive
```

Poi, in Ponte, premi «Ricontrolla»: deve comparire «rclone · gdrive:PonteBackup».

## Il backup

1. `VACUUM INTO` in un file `.partial`: una copia coerente anche ad app aperta.
2. `PRAGMA integrity_check` sulla copia, poi rinomina definitiva.
3. Manifest con l'impronta.
4. Rotazione locale (14).
5. Copia di `.db` e manifest nella destinazione (sempre via `.partial` nelle cartelle), poi rotazione dei soli backup **di questo computer** (30).
6. Aggiornamento di `sincronizzazione.json`: questo computer ora è allineato con questo backup.

**Automatico** (`BackupAutomatico`), all'avvio e poi ogni ora:
- se l'ultimo backup ha più di 24 ore, ne fa uno;
- se ci sono progressi nuovi e l'ultimo backup ha più di un'ora, ne fa uno;
- se un altro computer è più avanti, o c'è un conflitto, **non fa niente** finché non si sceglie.

Prima di applicare una migrazione dello schema, `Program.cs` fa un backup di sicurezza **solo locale**.

## Stato di sincronizzazione

Si confrontano tre impronte: quella di **questo database**, quella dell'**ultimo backup fuori** (di qualunque computer, dal suo manifest) e quella dell'**ultimo allineamento** di questo computer.

| Qui ≠ allineamento | Fuori ≠ allineamento | Stato | Cosa fare |
|---|---|---|---|
| no | no | ✅ Allineato | niente |
| sì | no | ⬆️ Da salvare | il backup automatico lo fa entro un'ora |
| no | sì | ⬇️ Da ripristinare | ripristinare il backup dell'altro computer |
| sì | sì | ⚠️ Conflitto | scegliere quale versione tenere |

Casi particolari:
- **Database vuoto e fuori ci sono progressi** (un computer appena installato): *da ripristinare*.
- **Backup senza manifest** fatto da questo computer o dalla versione precedente di Ponte: *da salvare*.
- **Dati diversi e nessun allineamento**: *sconosciuto*. La pagina propone le due scelte.

Con *da ripristinare* o *conflitto* la home mostra un avviso e il backup automatico si ferma: continuare a studiare su due versioni le separerebbe ancora di più.

### Esempio con due computer

1. Studi sul **portatile** → backup → fuori c'è `ponte_portatile_…` (allineato).
2. Accendi il **fisso**: Ponte vede che fuori c'è un backup più avanti del suo allineamento → *da ripristinare* → «Ripristina il backup di portatile».
3. Studi sul fisso → backup orario → fuori ora l'ultimo è `ponte_fisso_…`.
4. Torni sul portatile → *da ripristinare* → ripristini quello del fisso, e così via.

Se dimentichi il passo 2 e studi su entrambi, arrivi a un *conflitto*. Scegli una versione: l'altra resta comunque in un backup (`…_prima-del-ripristino`).

## Ripristino

Dalla pagina (pulsante **Ripristina** su un backup locale o remoto):

1. Controllo del nome: solo backup presenti negli elenchi, niente percorsi arbitrari.
2. Copia, o download con rclone, in un file temporaneo e `integrity_check`.
3. **Backup di sicurezza** dello stato attuale, solo locale: `…_prima-del-ripristino.db`.
4. Ripristino a caldo con l'API di backup di SQLite (`SqliteConnection.BackupDatabase`): il file del database resta lo stesso, i pool si svuotano.
5. `Migrate()`, se il backup viene da una versione vecchia, e reimport dei mazzi.
6. Nuovo allineamento, poi la pagina si ricarica.

### A mano, se l'app non parte

```bash
# con Ponte chiuso
cp dati/ponte.db dati/ponte.db.prima
cp dati/backup/ponte_<computer>_<data>_<ora>.db dati/ponte.db
# oppure da Drive con rclone:
rclone copyto gdrive:PonteBackup/ponte_<computer>_<data>_<ora>.db dati/ponte.db
```

Al riavvio Ponte applica le migrazioni e rilegge i mazzi. La pagina dei backup mostrerà *sconosciuto* finché non fai un backup o un ripristino dall'app.

## Problemi frequenti

| Sintomo | Causa probabile |
|---|---|
| «rclone non riesce a raggiungere gdrive» | rete assente o token scaduto: `rclone config reconnect gdrive:` |
| Nessun remote trovato ma `rclone listremotes` lo mostra | Ponte gira con un altro utente o un'altra configurazione: controlla `rclone config file` |
| «La cartella … non c'è» | disco esterno scollegato: i backup restano in locale e ripartono quando torna |
| Sempre «da salvare» | il backup automatico è disattivato da un errore: guarda il log di `dotnet run` |
