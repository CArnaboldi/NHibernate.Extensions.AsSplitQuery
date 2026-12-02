# Registro delle decisioni del proprietario

Decisioni del proprietario del repository, con data e fonte; parole alla lettera dove possibile, parafrasi dichiarata
altrimenti. Le scelte tecniche di chi implementa stanno nei documenti di disegno. Stati: `aperta` /
`consegnata in <task, commit>` / `riformulata col sì del <data>` / `abbandonata col sì del <data>`.

## U1 — Solo API pubbliche di NHibernate

- **Parole** (2026-12-02, brief `docs/v2/brief.md`): «siamo sicuri che non ci sia margine per rendere sicura
  l'implementazione di as spit query, facendole usare solo api pubbliche di nhibernate (capisco che questo magari
  voglia dire ribaltare pesantemente quella libreria) in modo da renderla teoricamente molto più robusta a piccole
  variazioni di nhibernate stesso?»
- **Definizione operativa**: la libreria usa solo tipi e membri `public` di NHibernate per lo scopo per cui sono
  pubblici; niente riflessione, niente stato interno letto o scritto, niente caricamento delle collezioni rifatto a
  mano. Esempio: le collezioni si caricano con `Query<Radice>().Where(...).FetchMany(c)` e le popola NHibernate, non
  scrivendo nei campi privati di `PersistentGenericBag`.
- **Stato**: aperta (disegno in `docs/v2/disegno.md`, criteri AC5, AC11).

## U2 — Fetch liberi e paging su qualsiasi query, in modo semplice

- **Parafrasi** (2026-12-02, brief): fare `FetchMany` e `Fetch` liberamente, potendo applicare il paging con `Skip` e
  `Take`, in qualsiasi query e indipendentemente dal codice che la costruisce, deve essere semplice.
- **Definizione operativa**: una query NHibernate LINQ qualsiasi con `Fetch/FetchMany/ThenFetch/ThenFetchMany` e
  `Where/OrderBy/Skip/Take` sulle radici si carica corretta aggiungendo una sola chiamata. Esempio:
  `q.FetchMany(o => o.Lines).ThenFetchMany(l => l.Components).Skip(50).Take(50).AsSplitQuery().ToListAsync()`
  restituisce le 50 radici della pagina con tutte le righe e tutti i componenti.
- **Stato**: aperta (disegno in `docs/v2/disegno.md`, criteri AC1-AC4, AC7).

## U3 — Libreria open

- **Parole** (2026-12-02, brief): «è e sarà una libreria open»
- **Definizione operativa**: codice, README e metadati del pacchetto restano generici, senza riferimenti a prodotti o
  clienti specifici. Esempio: gli esempi del README usano `Order`/`OrderLine`.
- **Stato**: aperta (criterio AC10).

## U4 — Test per la fase 2

- **Parole** (2026-12-02 ~06:15, risposta alla domanda «test sì/no: 7,5 h senza, 11 h con»): «ok test assplit»
- **Definizione operativa**: fase 2 in TDD, taglia 11 h. Test: l'oracolo (grafo confrontato col lazy load, duplicati
  compresi) per ogni forma supportata del disegno, più un test per ogni forma rifiutata (eccezione esplicita); ognuno
  visto rosso sull'asserzione prima del codice. I test 1.x che provano interni che spariscono si tolgono e il
  resoconto lo dice. Esempio: «bag sotto un proprietario condiviso» ha un test che confronta i contatti caricati con
  il lazy load e fallisce sui duplicati.
- **Stato**: aperta (piano in `docs/v2/piano.md`).

## U5 — Il repository pubblico parla solo della libreria

- **Parafrasi** (2026-12-02 ~06:20): il repository è pubblico, quindi non contiene riferimenti a contesti esterni alla
  libreria.
- **Definizione operativa**: documenti, task, diario, codice e messaggi di commit parlano solo della libreria. Esempio:
  le fonti esterne si citano come «valutazione precedente (non pubblicata)», senza percorsi o nomi di prodotti.
- **Stato**: consegnata nel commit di pulizia del 2026-12-02 (la storia precedente non è riscritta).
