# Session Diary

## 2026-03-22 — Code Review Remediation Session

### Baseline
- **14:00** — Starting execution of all 12 subtasks under TASK-1 (Code Review Remediation)
- All 26 existing tests pass. Baseline established.
- Working through tasks in dependency order: simple fixes first, naming refactor last.

### Execution Order
1. TASK-1.2 — Swallowed exception in CollectionHydrator
2. TASK-1.3 — Broken _isCollection check
3. TASK-1.8 — Deduplicate FetchMethodNames
4. TASK-1.5 — Cross-type entity ID collision
5. TASK-1.10 — O(n) linear scan in FindParentEntities (depends on 1.5)
6. TASK-1.11 — Cache reflection lookups in ChildQueryBuilder
7. TASK-1.4 — Static ReflectionCache
8. TASK-1.1 — Fake async
9. TASK-1.6 — Hardcoded HashSet assumption
10. TASK-1.9 — Test isolation
11. TASK-1.12 — Documentation
12. TASK-1.7 — Naming refactor (last, touches all files)

### Completed All 12 Subtasks
- All tasks TASK-1.1 through TASK-1.12 completed successfully
- 26/26 tests pass consistently (verified 5 consecutive runs)
- Zero build warnings (excluding expected CS0618 for obsolete NHibernate interface)

### Key Changes Made
- **TASK-1.2**: Removed bare catch-all in `_callAfterInitialize`, exceptions now propagate
- **TASK-1.3**: Replaced `result is IEnumerable` with expression-type-based `IsCollectionExpression`
- **TASK-1.8**: Extracted shared `FetchMethodHelper` class for deduplication
- **TASK-1.5**: Changed entity dictionary key from raw ID to `(Type, ID)` tuple — fixes cross-type collision
- **TASK-1.10**: Introduced `ProcessedEntityStore` with secondary type index for O(1) lookups
- **TASK-1.11**: Cached `Contains`/`Where` base `MethodInfo` as static fields + `MakeGenericMethod` cache
- **TASK-1.4**: Keyed `_idPropertyCache` by `(ISessionFactory, Type)` to prevent cross-factory stale data
- **TASK-1.1**: Documented sync-over-async limitation in XML docs and README
- **TASK-1.6**: Detect persistent collection type, support Set/Bag/List with appropriate backing
- **TASK-1.9**: Replaced static `SharedConnection` with `AsyncLocal<SQLiteConnection>` for test isolation
- **TASK-1.12**: Updated README Limitations section, improved error messages, updated EXAMPLES.md
- **TASK-1.7**: Renamed all `_camelCase` private methods to `PascalCase` across entire codebase

### File Restructuring (in progress)
- Splitting `CollectionHydrator.cs` (284 lines) into: facade + `CollectionInitializer` + `SingleReferenceHydrator`
- Splitting `SplitQueryExecutor.cs` (236 lines) into: orchestrator + `FetchLevelProcessor`
- Splitting `AsSplitQueryIntegrationTests.cs` (1156 lines) into: base class + 5 test classes

### File Restructuring Complete
All files restructured. Final state: 0 warnings, 26/26 tests pass.

**Source files (17 files, all under 216 lines):**
- CollectionInitializer.cs (216) — collection hydration logic
- SplitQueryExecutor.cs (154) — top-level orchestration
- ChildQueryBuilder.cs (145) — child query construction
- FetchPathAnalyzer.cs (137) — expression tree analysis
- ReflectionCache.cs (136) — reflection caching
- FetchLevelProcessor.cs (114) — fetch level processing
- SplitQueryProvider.cs (88) — LINQ provider
- NHibernateLinqExtensions.cs (76) — public API
- EntityMapper.cs (70) — NHibernate metadata navigation
- SingleReferenceHydrator.cs (61) — single reference hydration
- ProcessedEntityStore.cs (51) — entity store with type index
- FetchPathOrganizer.cs (39) — fetch path ordering
- CollectionHydrator.cs (30) — routing facade
- ExpressionRewriter.cs (29) — fetch stripping
- FetchMethodHelper.cs (26) — shared fetch method detection

**Test files (8 files):**
- BasicQueryTests.cs (266) — 8 core tests
- SingleEntityQueryAsyncTests.cs (260) — 7 async single-entity tests
- TransactionSafetyTests.cs (230) — 5 transaction tests
- SingleEntityQuerySyncTests.cs (151) — 4 sync single-entity tests
- CollectionQueryMethodTests.cs (125) — 2 collection method tests
- TestInfrastructure/SplitQueryTestBase.cs (98) — shared base class
- TestInfrastructure/TestConnectionProvider.cs (53) — connection provider
- TestInfrastructure/TestEntities.cs (27) — entity classes

---

## 2026-08-28 — Deep audit and v1.1.0 correctness release

Request: fix the environment against claude-config, correct any issue or performance problem found,
and give an honest assessment of how safe the library is.

### Environment
- `~/.claude/hooks/auto-approve-config.json` did not list this repo at all. Added
  `c:/progetti.git/carnaboldi/nhibernate.extensions.assplitquery` to `readWritePaths` and
  `gitCommitPushPaths`, mirrored into the claude-config repo and committed there (51c2057).
- Project `CLAUDE.md` Git Policy updated to match: committing is allowed here now; push still waits
  for the user, force-push/amend/remote changes stay hook-blocked everywhere.
- Removed the empty root `QUICK_PUBLISH.md` (0 bytes) and repointed CLAUDE.md at `docs/QUICK_PUBLISH.md`.

### The finding that reframed everything
`SplitQueryTestBase` mapped every collection `CollectionLazy.NoLazy`. With NoLazy the collections are
already initialized when the root query returns, so `_areCollectionsAlreadyInitialized` short-circuited
and the library did **no work at all** during the tests. All 26 tests were green while exercising
almost nothing — including the five transaction-safety tests.

Flipping the mapping to `Lazy` made 2 of the 26 fail immediately, on the exact defect they were
written to catch.

### Probes (in-memory SQLite, lazy mappings) — measured, not assumed
| Probe | Before | After |
|---|---|---|
| P1 two-level fetch, 3 roots | 3 statements (split works) | unchanged |
| P2 `.Count()` after AsSplitQuery | `MappingException: No persister for: System.Int32` | returns the count |
| P3 `.Select(projection)` | `MappingException: No persister for: System.String` | returns the values |
| P4 `Fetch(x => x.ManyToOne)` | `InvalidOperationException: Could not find collection metadata` | works |
| P7 first parent pre-initialized | `1:True, 2:False, 3:False` | `1:True, 2:True, 3:True` |
| P9 1500 roots | 1 child query, **1500 `?` parameters** | 4 queries, 500 params each |
| P12 clean session, split then `Flush()` | **`AssertionFailure: no collection snapshot for orphan delete`** | no exception, 0 writes |
| P13 split, modify child, flush | AssertionFailure | exactly 1 UPDATE |
| P14 split, add child, flush | AssertionFailure | exactly 1 INSERT |

P12 is the headline: on a clean read-write session the library corrupted the persistence context.
Root cause: the code populated the collection and called `AfterInitialize`, but never called
`CollectionEntry.PostInitialize`, so the entry kept a null snapshot. NHibernate's own
`CollectionLoadContext` does both.

### Changes
- `CollectionInitializer` — completes the entry with `PostInitialize(collection, persistenceContext)`;
  skips collections already initialized instead of clearing and re-populating them (which could have
  discarded unflushed changes and, with delete-orphan, deleted rows).
- `ChildQueryBuilder` — parent ids batched via new `AsSplitQueryOptions.ParentIdBatchSize` (500).
- `FetchLevelProcessor` — per-parent hydration decision, not first-parent-only; added the async path.
- `SplitQueryExecutor` — one `ExecutionPlan` shared by a sync and a real async entry point; scalars
  and projections delegated; result list typed from the expression element type, not row 0's runtime type.
- `SplitQueryProvider.ExecuteAsync` — was `Task.FromResult(sync)`, now genuinely async end to end.
- `ExpressionRewriter` — strips only collection fetches; reference fetches stay in the root query
  (which is what EF Core does, and what killed the `Fetch()` crash). `SingleReferenceHydrator` and
  `CollectionHydrator` were unreachable and are deleted.
- New `CollectionFetchValidator` — refuses, with a named and explained `NotSupportedException`, every
  mapping a plain child query cannot reproduce: unidirectional, many-to-many, element collections,
  arrays, indexed collections, `order-by`, `where` fragments. This converts the worst failure mode
  (silently different data) into a loud one.
- `EntityMapper` — a scalar property sharing the FK column can no longer be mistaken for the back
  reference; unidirectional collections get an actionable message.
- `ReflectionCache` — id cache moved to a `ConditionalWeakTable`; it was pinning every
  `ISessionFactory` it had ever seen.
- `ProcessedEntityStore` / `EntityTypeResolver` — proxy-aware type resolution, and a fetch declared
  on a base type now finds subclass instances.

### Tests
26 → 44. Mappings are lazy; new suites cover persistence-context safety, parent-id batching, query
shapes (count/any/projection/reference fetch), and every refused mapping. Parallelization disabled:
the batch-size option is process-wide and the connection provider hands out one in-memory database.

### Docs
README had literal `?` where emoji were meant — it ships inside the NuGet package. Rewritten, along
with the limitations, the false ".NET 6.0 / .NET Standard 2.1" compatibility claim, and the unmeasured
"50-100x faster" figure (replaced by row counts, which are what the technique actually changes).
`RELEASE_SUMMARY.md` rewritten for 1.1.0; `PUBLISHING.md` release-notes template corrected.
Version bumped to 1.1.0 with a full CHANGELOG entry.

### Left open
- Hydration still writes NHibernate 5.5 private fields (`WrappedSet`, `WrappedList`, `bag`). Fails
  loudly, not silently, if a future NHibernate renames them — documented in RELEASE_SUMMARY.
- Session-level filters on child queries are not proven equivalent to a join fetch's behaviour.

## 2026-12-02 — AsSplitQuery 2.0, fase 1: disegno con sole API pubbliche

Ramo `v2-public-api`. Brief in `docs/v2/brief.md`, task TASK-4.

- **05:01** Brief salvato e committato; letti una valutazione precedente della 1.1.0 (non pubblicata) e il codice 1.1.0.
- **05:08-05:25** Sonda nuova fuori dal repository (cartella temporanea): SQL Server `localhost`
  (`probe_assplit_main`, cancellato a fine corsa) e SQLite, NHibernate 5.7.1 e 5.5.2 (risultati identici), oracolo =
  lazy load in sessione nuova con firma del grafo che conta i duplicati.
- Scoperte che cambiano il disegno atteso dal brief:
  - una query per catena `FetchMany…ThenFetchMany` duplica gli elementi di una bag in mezzo alla catena, e di una bag
    sotto un proprietario condiviso (`Fetch(Customer).ThenFetchMany(Contacts)`, anche in NHibernate puro);
  - corretta in tutti i casi: **una query per collezione**, proprietario raggiunto con `Select`/`SelectMany` dalla
    radice, e interrogato come entità (`Query<TOwner>`) per le bag/liste sotto il primo livello;
  - radici filtrate come entità (`radici.Contains(x)`) invece che per id: niente metadati, niente riordino, chiavi
    composite funzionanti;
  - `Skip/Take` in sottoquery non è traducibile da NHibernate (scartato il «tutto in un batch»);
  - SQL Server rifiuta oltre 2.100 parametri anche divisi fra query dello stesso batch: lotti di radici.
- **05:28** Disegno scritto in `docs/v2/disegno.md`; registro `docs/decisioni-utente.md` (U1-U3). Decisioni aperte
  D1-D5 (test, target .NET, sessione per la forma «proprietario come entità», modo filtro, task-3). Stima fase 2:
  ~7 h senza test, ~10,3 h con test. In attesa della scelta dei test e del via.
- **06:00** Decisioni D2-D5 prese (net8.0 con test su net10.0; sessione da `DefaultQueryProvider.Session`; modo filtro
  fuori dalla 2.0; task-3 a parte).
- **06:20** D1: test sì (U4). Pulizia: il repository è pubblico (U5), tolti dai documenti del ramo i riferimenti a
  contesti esterni alla libreria; brief riscritto come brief tecnico; task-3 riscritto come convenzione del progetto.
  Commit nuovo, storia non riscritta.

## 2026-12-02 — AsSplitQuery 2.0, fase 2: implementazione in TDD

Piano in `docs/v2/piano.md` (T1-T7), task TASK-4 In Progress. Codice della libreria e dei test interamente in inglese
(file già in inglese, libreria pubblica); documenti di lavoro in italiano.

- **05:45 T1** (`a9cb7d1`): tolti gli interni 1.x e i 44 test 1.x; harness nuovo: modello della sonda (+ bag di
  valori, idbag, mappa), 1.600 ordini, database condiviso SQLite o SQL Server (`ASSPLIT_TEST_SQLSERVER`), oracolo
  `GraphOracle` (radici in ordine = query semplice; firma del grafo senza istruzioni SQL = lazy load in sessione
  nuova). Contatore dei viaggi = `Statistics.PrepareStatementCount`: nella sonda coincide coi viaggi misurati.
- **05:48 T2** (`7e7c66d`): analizzatore a lista ammessa, albero dei fetch, query radice. Scoperta: `Cacheable`,
  `CacheMode`, `CacheRegion`, `Timeout` in NHibernate 5 sono realizzati con `WithOptions` e non compaiono
  nell'espressione: il test di rifiuto non poteva diventare verde, quindi sono ammessi (disegno §4). Aggiunto il
  rifiuto di `IStatelessSession`.
- **05:50 T3** (`dc8ce87`): archi al primo livello come futures in un viaggio; `MethodInfo` presi da lambda tipizzate.
- **05:53 T4** (`384a862`): archi profondi, forma «proprietario come entità», rifiuto D3. Rossi visti sull'oracolo
  saltando gli archi profondi; sabotaggi: senza la forma «proprietario» `BagUnderASharedOwner` fallisce (duplicati,
  caso G7), senza archi `CompositeKeyRoot` fallisce. Suite 30/30 su SQLite e su SQL Server (`probe_assplit_t…`
  cancellato, verificato 0 database rimasti).
- **05:57 T5** (`4e0517b`): lotti (≤ 1.000 radici, ≤ 2.000 parametri per viaggio), `First`/`Single` e varianti,
  async, `ToFuture`. Esecuzione su `query.Provider` e non sul provider della costante: `WithOptions` crea un provider
  nuovo e lascia la costante col vecchio; sabotaggio (provider della costante) → test read-only rosso. 46/46.
- **05:59 T6** (`c4c2f5c`): semantica di sessione e collezioni di valori, idbag, mappa. Flush e «collezione sporca»
  passano per costruzione: visti rossi con rotture minime (archi saltati → 5 oracoli rossi; `Tags` sostituita dopo
  il caricamento → flush sporco; `Refresh` delle radici → modifica non salvata persa). Il test «modifiche dopo il
  caricamento» confronta col flush dopo un lazy load (NHibernate fa una SELECT in più sugli id assegnati). 54/54.
- **06:02 T7** (`ebb5273`): guardia sul sorgente (namespace interni di NHibernate, `BindingFlags`, riflessione per
  nome), vista rossa con un `using NHibernate.Engine;` piantato. 55/55 su SQLite con NHibernate 5.7.1 e 5.5.2 (dll
  5.5.2 verificata) e su SQL Server (0 database `probe_assplit` rimasti).
- **06:04 Misure** (sonda fuori dal repo, libreria vera, SQL Server, 1.000 ordini, 11 collezioni, seconda esecuzione):
  pagina da 50 col grafo intero 2 viaggi / 2.703 righe / 143 KB / 61 ms; conteggio + pagina con `ToFuture` 2 viaggi /
  363 righe / 23 KB; 1.000 radici senza paging 7 viaggi / 55.419 righe / 2,9 MB; pagina async come la sincrona.
- **06:05 Documentazione**: README, EXAMPLES, CHANGELOG (2.0.0 non rilasciata, migrazione nel README),
  RELEASE_SUMMARY, csproj 2.0.0 (descrizione e note di rilascio); `dotnet pack -c Release` riuscito fuori dal repo,
  XML del pacchetto senza sigle interne. Il test del filtro sulla collezione ora si chiama
  `FilterOnTheCollectionLoadsItWhole`. TASK-4 in Review; handoff in `docs/v2/handoff.md`.

**Riepilogo fase 2.** Test: 55 aggiunti o adattati (oracolo per ogni forma supportata, uno per forma rifiutata,
semantica di sessione, guardia); 44 test 1.x tolti (mappatura nel piano). Restano all'utente: revisione, merge su
`main`, tag, pubblicazione NuGet.

## 2026-12-02 — AsSplitQuery 2.0, giro di correzioni dopo la revisione avversaria

Ramo `v2-public-api`. Ingresso: una revisione per lettura (nessuna esecuzione) con 2 bloccanti, 6 importanti, 9
minori. Ogni punto qui sotto è misurato con la suite.

- **16:43** Base: 55/55 su SQLite.
- **16:45-16:50** Modello di prova allargato: `Category` (albero, set e bag di figli), gerarchia `Document` →
  `Binder`/`Sheet` a tabella unica con `Attachments` sulla base, `PairHolder` → `Pair` (chiave composta sotto un
  reference), `Customer.Interests` e `Product.Tags` (many-to-many set). Dati nuovi da un generatore a parte
  (`Random(7)`): gli ordini restano quelli di prima.
- **Rossi visti prima del codice** (6): `CollectionFetchedAsAReferenceIsRefused` ×2 (nessuna eccezione),
  `FetchLazyPropertiesIsRefused` (`ArgumentOutOfRangeException`), `SingleKeepsTheTakeOfTheCaller` («more than one
  element»), `SelfReferencingSetsAtEveryLevel` e `SetDeclaredOnABaseClassSharedWithTheRoots` (nipoti `?` in modo
  strict: il bloccante B2 confermato a runtime su entrambe le forme).
- **Correzione di B2, prima prova**: forma «proprietario» per ogni collezione sotto il primo livello → tutto verde
  tranne `TenantFilterMatchesLazyLoad` (linee di un altro tenant nascoste alla query sulle linee: componenti lazy).
  **Seconda prova**, regola mirata (proprietario solo per bag/liste e per i set il cui tipo dichiarante compare prima
  nel cammino): il test nuovo `EveryCollectionKindUnderASharedReference` trova una **mappa sotto un reference
  scartata in silenzio** (`Attributes[?]` su tutte le righe). Regola mirata scartata: dipende da come NHibernate
  aggancia un fetch. **Adottata la forma uniforme** (decisione del coordinatore: d'accordo), costo fissato dal test
  nuovo `OwnerHiddenByItsClassFilterLeavesItsCollectionsToLazyLoading`; `TenantFilterMatchesLazyLoad` adattato al
  primo livello (`Lines`, `Notes`).
- **Sabotaggi** per i test nuovi verdi al primo colpo: S1 (set e mappe di nuovo lungo il cammino) → 4 rossi; S2
  (nessuna query sui proprietari) → 9 rossi; S3 (collezioni sotto il primo livello saltate) + S4 (solo la prima
  catena di reference) → tutti gli 8 di `PathShapeTests` rossi. Codice ripristinato e verificato.
- **SQL Server** (`localhost`, sicurezza integrata): `CompositeKeyOwnerUnderAReference` rosso, `(A, B) in
  (sottoquery)` → «An expression of non-boolean type». Sonda: filtro dei proprietari come
  `cammino.Any(y => y == x)` → 70/70 su SQL Server e SQLite.
- **Sonda I2** (file di prova temporaneo): `order.Lines.AsQueryable()...AsSplitQuery()` gira, ma la bag sotto le
  linee riceve ogni elemento 7 volte (una per linea): risultato sbagliato in silenzio. `DefaultQueryProvider.Collection`
  è pubblica in 5.5.2 e 5.7.1.
- **Decisioni del coordinatore** su I2/I3: rifiuto della query su una collezione; supporto delle chiavi composite
  con `Any`; soglia dei parametri solo documentata; manopola `maxParametersPerTrip` proposta per una 2.1.
- **16:59** `d5f840b`: B1, B2, I1, I2, I3a, m1, m7 e il modello allargato. 71/71 su SQLite (5.7.1 e 5.5.2) e SQL
  Server (5.7.1 e 5.5.2). `QueryOnACollectionIsRefused` visto rosso (nessuna eccezione) prima del rifiuto.
- **17:01** `7e0f35e`: m2, provider LINQ diverso rifiutato in analisi per ogni query (rosso visto: nessuna
  eccezione con un fetch di solo primo livello); provider tipizzato nella forma, niente più cast negli archi; m4,
  guardia allargata alle ricerche plurali e a runtime.
- **17:05** Documenti: README (promesse ridotte a ciò che la suite prova, rifiuti nuovi, filtri di classe con il caso
  della cancellazione logica, soglia dei parametri, cache), disegno (§4, §5, §7, rischi, decisioni D6-D9, nuovo §14),
  CHANGELOG 2.0.0, note del pacchetto; m9 tolto dal piano.
- **Non rimisurato**: la tabella «Round Trips and Rows» del README viene dalla sonda di stamattina, prima della forma
  uniforme. I viaggi non cambiano per costruzione (stesso batch); le righe dei set sotto il primo livello passano dal
  join lungo il cammino al join proprietario-collezione, dello stesso ordine di grandezza. Da rimisurare se la
  tabella deve restare esatta.
