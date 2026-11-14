# Contribuire a Ponte

## Prima di cominciare

- .NET 10 SDK (`dotnet --version`); su Linux vedi «Su Linux» nel README.
- `dotnet tool install --global dotnet-ef` se devi creare migrazioni.
- Leggi [docs/ARCHITETTURA.md](docs/ARCHITETTURA.md). Se tocchi i contenuti, [docs/CONTENUTI.md](docs/CONTENUTI.md); se tocchi i backup, [docs/BACKUP.md](docs/BACKUP.md).

```bash
dotnet test                                              # 74 test, un paio di secondi
dotnet run --project src/Ponte --launch-profile http     # http://localhost:5089
```

Per provare senza toccare il tuo database e i tuoi backup veri:

```bash
Ponte__CartellaDati=/tmp/ponte-prova Ponte__CartellaCloud=/tmp/ponte-prova-cloud \
  dotnet run --project src/Ponte --no-launch-profile --urls http://localhost:5199
```

## Come lavoriamo

- **Branch** per ogni modifica, poi PR su `main`. `main` deve sempre compilare e passare i test.
- **Italiano** per nomi di classi, metodi, variabili e commenti, come nel resto del codice e in LifeCore. I commenti spiegano il *perché* (una scelta, un limite, un caso particolare), non riscrivono il codice.
- **Logica nei servizi, pagine sottili**: quello che si può testare sta in `Services/`.
- **Test** per ogni comportamento nuovo. Gli algoritmi con test puri; servizi e sessioni con SQLite in memoria (`DbDiProva`, `OrologioFinto`); file e backup in una cartella temporanea.
- **Contenuti**: mazzi, dialoghi e risorse sono controllati dai test. Lancia `dotnet test` prima di fare commit di un JSON.
- **Migrazioni**: `cd src/Ponte && dotnet ef migrations add NomeChiaro -o Data/Migrazioni`. Controlla i `defaultValue` delle colonne nuove (vedi ARCHITETTURA.md) e prova la migrazione su una **copia** di un database vero.
- **Interfaccia**: nessuna libreria UI. Colori solo dalle variabili CSS (`--primario`, `--scheda`, `--testo`…), così funzionano in chiaro/scuro e con tutte le palette. Controlla anche a 375 px di larghezza.
- **Privacy**: niente servizi esterni senza un interruttore spento di default e una riga che spieghi dove vanno i dati (vedi il riconoscimento vocale).

## Checklist della PR

- [ ] `dotnet test` verde
- [ ] provato nel browser, anche in tema scuro e su schermo stretto
- [ ] se c'è una migrazione: provata su una copia di un database con progressi
- [ ] README o `docs/` aggiornati se cambia qualcosa per chi usa o sviluppa l'app
