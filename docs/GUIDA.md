# 🌉 Guida a Ponte

Ponte ti aiuta a riattivare il **tedesco** e il **francese** con 20-30 minuti al giorno. Questa guida è per chi vuole solo studiare: niente programmazione.

---

## Aprire Ponte

Ponte gira sul tuo computer e si usa dal browser (Chrome è il migliore per le voci).

1. Apri il **Terminale** nella cartella di Ponte.
2. Scrivi `dotnet run --project src/Ponte --launch-profile http` e premi Invio.
3. Si apre il browser su Ponte. Se non si apre, vai su **http://localhost:5089**.

Lascia il Terminale aperto mentre studi; quando hai finito, chiudilo (o premi Ctrl+C). I tuoi progressi restano salvati.

> Se è la prima volta, serve .NET 10: le istruzioni sono nel README, alla voce «Su Linux». Se qualcuno ti ha installato Ponte, chiedi a lui.

---

## La tua giornata in 20-30 minuti

La pagina **Oggi** ti dice cosa fare, nell'ordine giusto:

1. **📅 Carte** (10-15 minuti): ripassi le carte in scadenza e ne impari qualcuna nuova.
2. **🎧 Shadowing** (5 minuti): ascolti e ripeti ad alta voce.
3. **💬 Conversazione** (facoltativa): un dialogo guidato o una sessione con l'IA.

Il riquadro 👉 in alto ti suggerisce sempre il passo successivo. Quando finisci le carte, la **serie 🔥** sale di un giorno: è il tuo contatore dei giorni di fila.

**Lingua in focus**: in alto scegli su cosa concentrarti (🇩🇪 o 🇫🇷). L'altra lingua resta in «ripasso leggero»: pochi ripassi al giorno, niente carte nuove, così non la dimentichi.

---

## Le carte

Ogni carta ti chiede di ricordare qualcosa. Leggila **ad alta voce**, prova a rispondere, poi gira la carta.

### Quanto te la ricordavi?

| Pulsante | Quando premerlo | Cosa succede |
|---|---|---|
| **Di nuovo** | non te la ricordavi | torna tra poche carte, e domani |
| **Difficile** | ricordata, ma a fatica | torna presto |
| **Bene** | ricordata | torna tra qualche giorno |
| **Facile** | subito, senza pensarci | torna molto più avanti |

Sotto ogni pulsante vedi **fra quanto** rivedrai la carta. Sii onesto: l'app funziona bene solo se i voti sono sinceri. Sbagliare non è un problema, è il modo in cui l'app capisce cosa ti serve.

### I tipi di carta

Una carta cambia forma man mano che la impari: prima la **capisci**, poi la sai **dire**.

| Tipo | Cosa vedi | Cosa fai |
|---|---|---|
| **Lingua → italiano** | la frase in tedesco/francese, letta ad alta voce | capisci cosa vuol dire |
| **Completa** | la frase con una parola mancante | la scrivi e premi Invio |
| **Solo ascolto** 🎧 | niente testo, solo l'audio | capisci a orecchio |
| **Italiano → lingua** | la frase in italiano | la dici ad alta voce in tedesco/francese |
| **Grammatica** 📏 | una frase con lo spazio vuoto e alcune scelte | scegli l'articolo o la forma giusta, poi leggi la regola |

I nomi hanno l'articolo colorato: **blu** maschile (der, le), **rosso** femminile (die, la), **verde** neutro (das).

Il 🌉 **ponte** sotto la risposta ti mostra la somiglianza con l'inglese (per il tedesco: *Haus* ≈ *house*) o con l'italiano (per il francese: *semaine* ≈ *settimana*). Serve a ricordare meglio.

### Tastiera

| Tasto | |
|---|---|
| `spazio` | gira la carta |
| `1` `2` `3` `4` | Di nuovo, Difficile, Bene, Facile (nella grammatica: scegli l'opzione) |
| `A` | riascolta |
| `Invio` | controlla la parola scritta, poi conferma il voto suggerito |

---

## Le altre attività

**🔁 Solo ripasso**: solo le carte in scadenza. Per i giorni con poco tempo.

**✨ Altre carte nuove**: un blocco extra di carte nuove. Ricorda che ogni carta nuova porta ripassi nei giorni dopo.

**🗣️ Produzione**: solo le carte "italiano → lingua", "completa" e "solo ascolto". Si sbloccano da sole quando una carta la riconosci bene da almeno una settimana.

**🎧 Shadowing**: ascolti una frase e la ripeti subito, quasi sopra l'audio, imitando ritmo e melodia come un'eco. Con **🎙 Registrati** e **↔ Confronta** senti l'originale e poi te stesso. La **modalità guidata** fa tutto da sola: lento, pausa per ripetere, normale, pausa, frase dopo.

**💬 Conversazione**: dialoghi di situazioni vere (bar, stazione, ristorante…). L'altra persona parla, tu rispondi ad alta voce seguendo il compito in italiano, poi confronti con la risposta modello. Le frasi difficili le aggiungi alle tue carte con un clic.

**🤖 Sessione con l'IA**: una conversazione libera con Claude (o con un'altra IA), usando il tuo abbonamento.
1. Scegli il tipo di conversazione e premi **Prepara il prompt**: Ponte scrive per l'IA chi sei, a che livello, quali parole stai imparando.
2. Incollalo in una chat nuova di Claude e conversa, anche a voce. Se ti blocchi di' «aiuto»; per finire di' «FINE».
3. Copia il resoconto che l'IA scrive alla fine e incollalo in Ponte: errori e frasi nuove diventano carte.

**📏 Grammatica**: articoli e verbi, per tedesco e francese, con tabelle e trucchi da consultare e carte per allenarti. Ogni giorno qualche carta di grammatica entra anche nella sessione normale.

**🃏 Carte**: aggiungi le tue frasi (una frase sentita in un film, una parola del lavoro). Le tue carte arrivano prima delle altre.

**📚 Risorse**: podcast, video e serie adatti al tuo livello. Ascoltare ogni giorno qualcosa che capisci al 70-80% è il «carburante» della lingua.

---

## Un esercizio iniziato va finito

Se esci a metà di una sessione, dello shadowing o di un dialogo, Ponte ti chiede conferma e **ricorda dove eri**. Quando torni riprendi da lì, e la pagina Oggi ti mostra «⏳ Hai iniziato e non hai finito». L'esercizio conta come fatto solo quando lo completi.

---

## Capire le statistiche

- **Livello stimato** (A1, A2, B1): una stima dalle parole che riconosci con sicurezza. È indicativa, ma ti dice quali risorse scegliere.
- **Ritenzione**: la percentuale di ripassi in cui ti ricordavi la carta. **Intorno al 90%** va benissimo. Molto sotto vuol dire troppe carte nuove (abbassale in Impostazioni); molto sopra vuol dire che puoi aumentarle.
- **Calendario**: più scuro = più studio; il bordo indica i giorni con la sessione completata.
- **Carte più difficili**: per queste aiuta inventare un'immagine buffa o una frase tua.

---

## Impostazioni utili

| Cosa | Quando cambiarla |
|---|---|
| Carte nuove al giorno (10) | troppi ripassi? abbassa a 5-7. Troppo facile? alza |
| Nuove di grammatica e di produzione (5) | come sopra |
| Minuti di shadowing (5) | se vuoi lavorare di più sulla pronuncia |
| Velocità della voce | più lenta all'inizio, poi normale |
| Algoritmo FSRS e ritenzione desiderata | lascia FSRS e 90%, se non hai motivi per cambiare |
| Riconoscimento vocale | spento: se lo accendi, in Chrome l'audio va a Google |

In alto a destra: **🌙/☀️** per il tema chiaro o scuro, **🎨** per i colori (Classico, Vetro, Aurora, Sabbia).

**La voce è robotica?** Usa Chrome. Sul Mac scarica una voce "Premium" (Impostazioni di Sistema → Accessibilità → Contenuto letto ad alta voce).

---

## I backup, in breve

Ponte salva da solo una copia dei tuoi progressi **ogni giorno**, e ogni ora se hai studiato. Le copie vanno su **Google Drive** (o in una cartella che scegli tu, ad esempio un disco esterno). La pagina Impostazioni → *Database e backup* ti dice se è tutto a posto (✅) o cosa fare.

**Se studi su due computer**, una sola regola: quando accendi l'altro computer e Ponte dice **«⬇️ Su … hai studiato più di recente»**, premi **Ripristina** prima di studiare. Così continui esattamente da dove eri.

Hai cancellato qualcosa per sbaglio? In *Database e backup* scegli un backup di prima e premi **Ripristina**. Lo stato di adesso viene comunque salvato prima, così puoi sempre tornare indietro.

---

## Domande frequenti

**Ho troppe carte da ripassare.** Fai qualche giorno di «Solo ripasso» e abbassa le carte nuove al giorno. I ripassi calano da soli.

**Ho saltato un giorno.** Nessun problema: le carte aspettano. La serie riparte, ma i progressi restano.

**Ho premuto il voto sbagliato.** Non succede niente di grave: la carta tornerà un po' prima o un po' dopo e l'app si corregge.

**Voglio passare al francese.** In Oggi tocca 🇫🇷 Francese: diventa la lingua in focus, e il tedesco va in ripasso leggero.

**Il microfono non funziona.** La prima volta il browser chiede il permesso: consentilo. Su Mac controlla anche Impostazioni di Sistema → Privacy → Microfono.

**Posso usarla dal telefono?** Sì, se il computer è acceso e siete sulla stessa rete (o con Tailscale): vedi il README.
