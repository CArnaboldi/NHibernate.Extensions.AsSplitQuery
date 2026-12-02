# AsSplitQuery 2.0 — brief tecnico

Ramo `v2-public-api`. Licenza MIT: la libreria è e resta open. Merge su `main`, tag e pubblicazione su NuGet restano
al proprietario del repository.

## Obiettivo

Riscrivere AsSplitQuery usando **solo API pubbliche di NHibernate**, così che piccole variazioni interne di NHibernate
non la rompano. Con una sola chiamata, qualsiasi query LINQ di NHibernate deve poter usare liberamente `Fetch`,
`FetchMany`, `ThenFetch`, `ThenFetchMany` insieme a `Where`, `OrderBy`, `Skip`, `Take` sulle **radici**:

- nessun figlio o nipote perso;
- niente prodotto cartesiano fra collezioni sorelle;
- niente N+1.

## Vincoli

- Via provider sostitutivo, inizializzazione manuale delle collezioni, validatori su campi privati, riflessione su
  interni, cast a classi di implementazione (`SessionFactoryImpl`, `AbstractCollectionPersister`, …). Si tiene
  l'analisi dell'albero dell'espressione.
- Le collezioni le popola NHibernate con le sue query.
- Le forme di query non riconosciute (`Select` prima dei fetch, `GroupBy`, join espliciti, …) sollevano un'eccezione
  esplicita: mai un'esecuzione sbagliata in silenzio.
- `ToFuture`, `WithOptions` e le varianti async funzionano o sono rifiutate esplicitamente.
- Pagine oltre ~2.000 radici spezzate in lotti.
- Da valutare e misurare: batch fetching pubblico (`batch-size`, `NHibernateUtil.Initialize`).
- API pubblica generica: nessun riferimento a prodotti o clienti specifici nel codice e nei testi del pacchetto.

## Prove

- SQL Server `localhost` (solo database con prefisso `probe_assplit_`, cancellati a fine prova) e SQLite.
- NHibernate 5.7.1 (più la versione minima supportata); target .NET da valutare (oggi `net8.0`).
- Oracolo: lo stesso grafo caricato da NHibernate senza AsSplitQuery (lazy load).
- Casi: bag, set, list, many-to-many, rami sorelli in profondità (stesso livello intermedio in due rami), collezioni
  già caricate e modificate in sessione, filtro di classe (es. tenant), flush pulito dopo il caricamento, reference
  sotto una collezione, futures, opzioni di query, pagine grandi. Misure di byte e viaggi per futures e batch fetching.

## Fasi

1. Disegno in [disegno.md](disegno.md): forme supportate e rifiutate, algoritmo, varianti, rischi, stima.
2. Implementazione, dopo la scelta sui test (registro: [../decisioni-utente.md](../decisioni-utente.md), U4).

Build e suite a priorità bassa (BelowNormal): il PC è condiviso con altro lavoro.
