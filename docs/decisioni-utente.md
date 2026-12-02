# Registro delle decisioni dell'utente

Parole dell'utente alla lettera, con data e fonte. Separato dalle scelte del worker (quelle stanno nei documenti di
disegno). Stati: `aperta` / `consegnata in <task, commit>` / `riformulata col sì del <data>` / `abbandonata col sì del <data>`.

## U1 — Solo API pubbliche di NHibernate

- **Parole** (2026-12-02, brief del direttore, `docs/v2/brief.md`): «siamo sicuri che non ci sia margine per rendere
  sicura l'implementazione di as spit query, facendole usare solo api pubbliche di nhibernate (capisco che questo
  magari voglia dire ribaltare pesantemente quella libreria) in modo da renderla teoricamente molto più robusta a
  piccole variazioni di nhibernate stesso?»
- **Definizione operativa**: la libreria usa solo tipi e membri `public` di NHibernate per lo scopo per cui sono
  pubblici; niente riflessione, niente stato interno letto o scritto, niente caricamento delle collezioni rifatto a
  mano. Esempio: le collezioni si caricano con `Query<Radice>().Where(...).FetchMany(c)` e le popola NHibernate, non
  scrivendo nei campi privati di `PersistentGenericBag`.
- **Stato**: aperta (disegno in `docs/v2/disegno.md`, criteri AC5, AC11).

## U2 — Fetch liberi e paging su qualsiasi query, in modo semplice

- **Parole** (2026-12-02, brief): «l'implementazione che immagino dovrebbe essere tale per cui il fatto di fere
  fetchmany e fetch liberamente potendo applicare il paging con skip e take, in qualisasi query, a prescindere da
  smartrepo, dovrebbe essere semplice»
- **Definizione operativa**: una query NHibernate LINQ qualsiasi con `Fetch/FetchMany/ThenFetch/ThenFetchMany` e
  `Where/OrderBy/Skip/Take` sulle radici si carica corretta aggiungendo una sola chiamata. Esempio:
  `q.FetchMany(o => o.Lines).ThenFetchMany(l => l.Components).Skip(50).Take(50).AsSplitQuery().ToListAsync()`
  restituisce le 50 radici della pagina con tutte le righe e tutti i componenti.
- **Stato**: aperta (disegno in `docs/v2/disegno.md`, criteri AC1-AC4, AC7).

## U3 — Libreria open

- **Parole** (2026-12-02, brief): «è e sarà una libreria open»
- **Definizione operativa**: codice, README e metadati del pacchetto restano generici, senza riferimenti a prodotti o
  clienti specifici. Esempio: gli esempi del README usano `Order`/`OrderLine`, non entità di un prodotto aziendale.
- **Stato**: aperta (criterio AC10).
