# AsSplitQuery 2.0 — piano di implementazione (fase 2)

> **Esecuzione:** nativa (superpowers:executing-plans), un task alla volta, TDD (superpowers:test-driven-development).
> Passi con caselle `- [ ]`.

**Obiettivo:** riscrivere la libreria secondo il disegno: `AsSplitQuery()` in fondo alla catena, una query per
collezione filtrata sulle radici caricate, solo API pubbliche di NHibernate.

**Architettura:** un analizzatore valida la catena (lista ammessa) e costruisce l'albero dei fetch e la query radice;
un costruttore di archi produce una query LINQ per ogni collezione; un esecutore carica le radici e poi gli archi a
lotti, come futures in un solo viaggio per lotto. I `MethodInfo` generici e le istanze generiche stanno in una sola
classe (`QueryableMethods`).

**Tecnologie:** C# 13, `net8.0` (pacchetto), `net10.0` (test), NHibernate `>= 5.5.2` (test su 5.7.1 e 5.5.2),
xUnit 2.9, FluentAssertions 7, SQLite (`System.Data.SQLite.Core`), SQL Server `localhost` (`Microsoft.Data.SqlClient`).

**Spec:** [disegno.md](disegno.md) (§2 API, §4 forme, §5 algoritmo, §7 semantica, §11 criteri AC1-AC11).

## Vincoli globali

- Solo tipi e membri `public` di NHibernate; nessun `NHibernate.Impl`, `NHibernate.Persister`, nessuna `BindingFlags.NonPublic`.
  `MethodInfo` presi da lambda tipizzate (`QueryableMethods`), mai per nome stringa; `MakeGenericMethod` solo lì.
- Unico contatto oltre il LINQ: `DefaultQueryProvider.Session` → costruttore `NhQueryable<T>(ISessionImplementor)` (D3).
- Ogni rifiuto: `NotSupportedException` sollevata da `AsSplitQuery()`, prima di qualsiasi SQL.
- Lotto = `min(1000, floor(2000 / numero di archi))` radici.
- Metodi privati `_camelCase`; commenti in italiano; identificatori e messaggi d'eccezione in inglese.
- Nessun riferimento a prodotti o clienti specifici in codice, README, metadati.
- Build e test a priorità BelowNormal; database SQL Server solo `probe_assplit_*`, cancellati a fine corsa.

## Review Focus

1. Reference nulla lungo il cammino del proprietario (`Fetch(o => o.Customer).ThenFetchMany(c => c.Contacts)` con
   ordini senza cliente): le radici senza cliente restano, le altre hanno i contatti giusti → dati del test T4.
2. `Where` sulla collezione stessa (`o.Lines.Any(...)`) più `FetchMany(o => o.Lines)`: collezioni intere, non filtrate → T3.
3. Radici già in sessione come proxy non inizializzati (`session.Load`) prima della query → oracolo uguale → T6.
4. Confini di lotto con più archi (3 archi → lotti da 666; 1.500 radici → 3 lotti, 4 viaggi) → T5.
5. Query da `IStatelessSession` (niente mappa d'identità: le collezioni caricate dagli archi non arriverebbero alle
   radici) → rifiutata → T2.

## Struttura dei file

| File (`src/NHibernate.Extensions.AsSplitQuery/`) | Responsabilità |
|---|---|
| `NHibernateLinqExtensions.cs` (riscritto) | `AsSplitQuery<T>(this IQueryable<T>)`: analizza e restituisce `SplitQuery<T>` |
| `SplitQuery.cs` | API terminale: `ToList`, `First…`, `Single…`, `ToFuture`, varianti async |
| `SplitFuture.cs` | `GetEnumerable` / `GetEnumerableAsync` |
| `SplitQueryAnalyzer.cs` | lista ammessa, albero dei fetch, espressione radice, rifiuti |
| `SplitQueryShape.cs` | esito dell'analisi: espressione radice, sorgente, provider, nodi-collezione |
| `FetchNode.cs` | nodo dell'albero: proprietà, selettore dell'utente, reference/collezione, figli |
| `SplitQueryEdgeBuilder.cs` | query di un arco per un lotto di radici (§5 passo 3) |
| `SplitQueryExecutor.cs` | radici, lotti, futures degli archi; sync e async |
| `QueryableMethods.cs` | `MethodInfo` generici e istanze generiche (unica classe con `MakeGenericMethod`) |

Spariscono: `AsSplitQueryOptions`, `ChildQueryBuilder`, `CollectionFetchValidator`, `CollectionInitializer`,
`EntityMapper`, `EntityTypeResolver`, `ExpressionRewriter`, `FetchLevelProcessor`, `FetchMethodHelper`,
`FetchPathAnalyzer`, `FetchPathOrganizer`, `PersistentCollectionResolver`, `ProcessedEntityStore`, `ReflectionCache`,
`SplitQueryProvider`, `Models/`.

Test (`tests/NHibernate.Extensions.AsSplitQuery.Tests/`): `Infrastructure/` (modello, mapping hbm, database, oracolo,
contatore di viaggi) e un file per area: `RefusedShapeTests`, `RootQueryTests`, `FirstLevelCollectionTests`,
`DeepCollectionTests`, `ExecutionModeTests`, `SessionSemanticsTests`, `PublicSurfaceGuardTests`.
I 44 test 1.x si tolgono tutti al T1 (non compilano con l'API 2.0); i comportamenti che restano validi rientrano
come test nuovi (tabella in fondo).

## Interfacce

```csharp
public static class NHibernateLinqExtensions
{ public static SplitQuery<T> AsSplitQuery<T>(this IQueryable<T> query); }

public sealed class SplitQuery<T>
{
    public List<T> ToList();                          public Task<List<T>> ToListAsync(CancellationToken ct = default);
    public T First();  public T? FirstOrDefault();    public Task<T> FirstAsync(CancellationToken ct = default); public Task<T?> FirstOrDefaultAsync(CancellationToken ct = default);
    public T Single(); public T? SingleOrDefault();   public Task<T> SingleAsync(CancellationToken ct = default); public Task<T?> SingleOrDefaultAsync(CancellationToken ct = default);
    public SplitFuture<T> ToFuture();
}

public sealed class SplitFuture<T>
{ public IEnumerable<T> GetEnumerable(); public Task<IEnumerable<T>> GetEnumerableAsync(CancellationToken ct = default); }

internal sealed class FetchNode
{
    public MemberInfo Member { get; }  public LambdaExpression Selector { get; }  public bool IsCollection { get; }
    public FetchNode? Parent { get; }  public IReadOnlyList<FetchNode> Children { get; }
    public Type OwnerType { get; }     public Type RelatedType { get; }   // tipo dell'elemento per le collezioni
    public bool RequiresOwnerQuery { get; } // collezione, Parent non nullo, tipo CLR non ISet<>/IDictionary<,>
    public FetchNode GetOrAddChild(LambdaExpression selector, bool isCollection);
}

internal sealed class SplitQueryShape
{
    public Expression RootExpression { get; }  public ConstantExpression Source { get; }
    public IQueryProvider Provider { get; }    public IReadOnlyList<FetchNode> Collections { get; } // in ordine d'albero
}

internal static class SplitQueryAnalyzer { public static SplitQueryShape Analyze(IQueryable query); }
internal static class SplitQueryEdgeBuilder { public static IQueryable Build(SplitQueryShape shape, FetchNode collection, IReadOnlyList<object> lot); }
internal static class SplitQueryExecutor
{
    public static void LoadCollections(SplitQueryShape shape, IReadOnlyList<object> roots);
    public static Task LoadCollectionsAsync(SplitQueryShape shape, IReadOnlyList<object> roots, CancellationToken ct);
    public static int LotSize(int edgeCount); // min(1000, 2000 / edgeCount)
}
```

Messaggi (copia esatta):

- operatore: `AsSplitQuery() does not support the '{name}' operator. Before AsSplitQuery() use only Where, OrderBy, OrderByDescending, ThenBy, ThenByDescending, Skip, Take, Distinct, Fetch, FetchMany, ThenFetch and ThenFetchMany.`
- opzioni obsolete: `AsSplitQuery() does not support '{name}'; set query options with WithOptions(...) instead.`
- sorgente: `AsSplitQuery() requires a query created by ISession.Query<T>().`
- sessione stateless: `AsSplitQuery() requires a stateful ISession: a stateless session does not share entity instances between queries.`
- selettore: `AsSplitQuery() requires fetch selectors that access a mapped property directly, such as o => o.Lines; found '{selector}'.`
- provider (D3): `AsSplitQuery() loads '{owner}.{property}' by querying its owners as entities, which requires NHibernate's default LINQ provider; this query uses '{provider}'.`

## Oracolo dei test

`GraphOracle.AssertMatchesLazyLoad(query, splitResult, params string[] paths)`: (1) gli id delle radici, in ordine,
sono quelli della stessa query senza fetch e senza `AsSplitQuery` (AC1); (2) la firma del grafo sui cammini dati
(`"Lines.Components.Parts"`: id ordinati, duplicati delle bag tenuti, liste in ordine d'indice) si calcola nella
sessione della query **senza alcuna istruzione SQL** (contatore di viaggi fermo: niente perso, niente N+1) ed è
uguale alla firma calcolata per lazy load in una sessione nuova, con gli stessi filtri (AC2).
`TripCounter`: `ISessionFactory.Statistics.PrepareStatementCount` (un comando per viaggio, anche per un batch di
futures: verificato al T1 con la sonda, prima di usarlo). `TestDatabase`: SQLite su file temporaneo di default;
SQL Server se la variabile `ASSPLIT_TEST_SQLSERVER` contiene la stringa di connessione a `master` (database
`probe_assplit_t<8 cifre>`, cancellato al `Dispose`).

---

### Task 1: pulizia, progetto, infrastruttura dei test, scheletro pubblico (0,8 h)

**File:** cancella i file 1.x sopra e tutti i test 1.x; crea `SplitQuery.cs`, `SplitFuture.cs`, riscrive
`NHibernateLinqExtensions.cs`; test: `Infrastructure/{TestModel.cs, TestMapping.hbm.xml, TestDatabase.cs, TestData.cs,
GraphOracle.cs, TripCounter.cs}` (modello e dati portati dalla sonda: ordini con `Lines` set, `Notes` bag, `Tags`
many-to-many, `Steps` list, `Shipments` bag → `Packages` set, `Customer` → `Contacts` bag, clienti condivisi fra
ordini e ordini senza cliente, `Lines` → `Components` set → `Parts` bag, `Discounts` bag, `Product`; `Pair` a chiave
composita → `Items` bag; filtro `tenant` su `Order` e `OrderLine`).

- [ ] csproj dei test: `net10.0`, `NHibernate` `$(NHibernateVersion)` (default `5.7.1`), `Microsoft.Data.SqlClient` 6.1.1.
- [ ] Scheletro: `AsSplitQuery()` restituisce `SplitQuery<T>`; ogni metodo terminale restituisce vuoto/default.
- [ ] Verifica del contatore con la sonda: un batch di due futures = 1 su `PrepareStatementCount` (SQLite e SQL Server).
- [ ] Build verde; commit `refactor!: drop the 1.x internals and set up the 2.0 test harness`.

### Task 2: analisi e query radice (1,3 h)

**Test** `RefusedShapeTests` (teoria, una riga per forma; l'eccezione esce da `AsSplitQuery()`, contatore a 0):
`Select`, `SelectMany`, `GroupBy`, `Join`, `GroupJoin`, `OfType`, `Cast`, `Concat`, `Union`, `Reverse`,
`DefaultIfEmpty`, `WithLock` → messaggio operatore; `Cacheable`, `CacheMode`, `CacheRegion`, `Timeout` → messaggio
opzioni; `new List<Order>().AsQueryable()` → messaggio sorgente; query da `IStatelessSession` → messaggio stateless;
`FetchMany(o => o.Lines.Where(l => l.Qty > 1))` → messaggio selettore.
**Test** `RootQueryTests`: `RootsKeepTheOrderAndPageOfThePlainQuery` (Where + OrderByDescending + ThenBy + Skip 10
Take 20, `Fetch(o => o.Customer)`: radici = query semplice, `Customer` inizializzato, 1 viaggio);
`EmptyPageRunsOneTrip` (Skip oltre la fine, `FetchMany(Lines)`: lista vuota, 1 viaggio).

- [ ] Test rossi sull'asserzione (lo scheletro accetta tutto e restituisce vuoto).
- [ ] `SplitQueryAnalyzer.Analyze`: discesa da `Arguments[0]` fino alla `ConstantExpression` (`NhQueryable<>`);
      catena rimessa in ordine sorgente; `Fetch/FetchMany` aprono una catena dalla radice, `ThenFetch*` la
      proseguono; nodi condivisi per `MemberInfo`. Radice: si tiene ogni chiamata non-fetch e ogni fetch di una catena
      ancora di sole reference; dal primo nodo-collezione la catena si toglie fino alla sua fine.
- [ ] `SplitQuery<T>.ToList` esegue `Provider.CreateQuery<T>(RootExpression)`; verdi; commit.

### Task 3: archi al primo livello (1,5 h)

**Test** `FirstLevelCollectionTests` (oracolo su pagina da 50, `OrderBy(Id)`): `SetIsLoaded` (`Lines`),
`BagIsLoaded` (`Notes`), `ListIsLoaded` (`Steps`), `ManyToManyIsLoaded` (`Tags`),
`SiblingCollectionsTakeOneQueryEachInOneTrip` (le quattro insieme: oracolo + 2 viaggi),
`ReferenceUnderCollectionComesWithIt` (`FetchMany(Lines).ThenFetch(Product)`: oracolo su `Lines.Product`, 2 viaggi),
`FilterOnTheCollectionDoesNotTrimIt` (`Where(o => o.Lines.Any(l => l.Qty > 3))` + `FetchMany(Lines)`).

- [ ] Rossi (lo scheletro non carica collezioni: firma lazy diversa o istruzioni durante la firma).
- [ ] `QueryableMethods`, `SplitQueryEdgeBuilder.Build` per nodi con `Parent == null`: `sorgente.Where(r => lotto.Contains(r)).FetchMany(C)` + `ThenFetch` per ogni catena di reference sotto C.
- [ ] `SplitQueryExecutor.LoadCollections`: un lotto, futures di tutti gli archi, enumerati tutti; verdi; commit.

### Task 4: archi profondi (1,7 h) — poi TAPPA

**Test** `DeepCollectionTests`: `NestedSetThenBag` (`Lines.Components.Parts`), `BagInTheMiddleOfAChain`
(`Shipments.Packages`, caso B), `BagUnderASharedOwner` (`Fetch(Customer).ThenFetchMany(Contacts)`, clienti condivisi
e ordini senza cliente, caso G8), `SiblingBranchesUnderOneCollection` (`Lines.Components`, `Lines.Discounts`,
`Lines.Product` in tre catene: un solo arco `Lines`, 2 viaggi), `CompositeKeyRoot` (`Pair.Items`),
`OwnerQueryNeedsTheDefaultProvider` (rifiuto D3 con un provider che avvolge `DefaultQueryProvider`; contatore a 0).

- [ ] Rossi; poi cammino `Select`/`SelectMany` con i lambda dell'utente; forma «proprietario come entità» per
      `RequiresOwnerQuery` (`QueryableMethods.NewNhQueryable(ownerType, session)` sul provider dell'utente,
      `Where(x => cammino.Contains(x)).FetchMany(C)`); rifiuto D3 nell'analizzatore.
- [ ] Verdi; commit; **TAPPA** al direttore con viaggi e byte del caso `BagUnderASharedOwner` su SQL Server.

### Task 5: lotti e modi di esecuzione (1,5 h)

**Test** `ExecutionModeTests`: `LargePageIsSplitIntoLots` (1.500 radici, 3 archi → 4 viaggi, oracolo; su SQL Server
nessun errore di parametri), `FirstAndSingleFollowLinq` (teoria: `First`/`Single` su vuoto → `InvalidOperationException`,
`Single` su due → `InvalidOperationException` senza viaggi degli archi, `…OrDefault` su vuoto → `null`; su uno: oracolo),
`AsyncMatchesSync` (`ToListAsync`, `FirstAsync`, `SingleOrDefaultAsync`: oracolo), `FutureSharesTheTripWithOtherFutures`
(`ToFutureValue(LongCount)` + `ToFuture()` + lettura: 2 viaggi in tutto, oracolo, anche `GetEnumerableAsync`),
`WithOptionsReachesTheEdges` (`WithOptions(o => o.SetReadOnly(true))`: radici e figli in sola lettura).

- [ ] Rossi; `LotSize`, `First/Single` con `Take(1)`/`Take(2)`, async con `ToListAsync`/`GetEnumerableAsync`,
      `SplitFuture<T>` (radice registrata subito con `ToFuture()`, archi alla prima lettura); verdi; commit.

### Task 6: semantica di sessione e tipi di collezione non ancora provati (1,2 h)

**Test** `SessionSemanticsTests`: `FlushAfterLoadWritesNothing`, `InitializedDirtyCollectionIsLeftAlone` (caso K),
`ProxyRootsAlreadyInSession`, `TenantFilterMatchesLazyLoad` (filtro attivo nelle due sessioni dell'oracolo),
`ChangesAfterLoadAreSavedNormally` (modifica, aggiunta, rollback: adattato da `TransactionSafetyTests` 1.x);
tipi: `ElementBag` (`Order.Labels`, `IList<string>`), `IdBag` (`Order.Watchers`), `ElementMap` (`Order.Attributes`,
`IDictionary<string,string>`) al primo livello. Un tipo che NHibernate non sa caricare per arco → rifiuto esplicito
con test, e riga nel disegno §4.

- [ ] Rossi dove il comportamento è nuovo; i test che passano subito per costruzione (flush, K) li si vede rossi con
      una rottura minima (archi eseguiti due volte / `Clear` della collezione) e si annota; commit.

### Task 7: guardia, piattaforme, documentazione, misure, consegna (2 h)

- [ ] `PublicSurfaceGuardTests.SourceUsesOnlyPublicNHibernateApi`: nessun file di `src/` contiene `NHibernate.Impl`,
      `NHibernate.Persister`, `BindingFlags.NonPublic`, `GetField(`, `GetProperty(` (visto rosso aggiungendo una riga).
- [ ] Suite: SQLite su 5.7.1 e 5.5.2; SQL Server su 5.7.1; database `probe_assplit_*` cancellati.
- [ ] csproj: `Version` 2.0.0, descrizione e note di rilascio 2.0; README (uso, forme, limiti: R5-R7, chiavi composite
      e parametri, ordine con paging, batch fetching come alternativa), `docs/EXAMPLES.md`, `docs/CHANGELOG.md`,
      migrazione 1.x → 2.0; `dotnet pack -c Release` senza avvisi nuovi.
- [ ] Misure finali con la sonda rifatta sulla libreria (SQL Server): pagina da 50 con tutti gli archi, `ToFuture`
      con conteggio, 1.500 radici: viaggi, righe, byte.
- [ ] `docs/v2/handoff.md`, diario, task-4 → Review; commit e push; **FINITO**.

## Test 1.x: dove finiscono

| Test 1.x | Sorte |
|---|---|
| `BasicQueryTests` (8), `CollectionQueryMethodTests` (2) | adattati: oracolo di T3/T4 e `ExecutionModeTests` |
| `SingleEntityQuerySyncTests` (4), `SingleEntityQueryAsyncTests` (7) | adattati: `FirstAndSingleFollowLinq`, `AsyncMatchesSync` |
| `TransactionSafetyTests` (5), `PersistenceContextSafetyTests` (5) | adattati: `SessionSemanticsTests` |
| `ParentIdBatchingTests` (3) | adattati: `LargePageIsSplitIntoLots`; tolto `BatchSize_RejectsNonPositiveValues` (opzione sparita) |
| `QueryShapeTests` (6) | tolti: conteggi e proiezioni dopo `AsSplitQuery()` non compilano più; reference + collezione adattato in T4 |
| `UnsupportedMappingTests` (4) | tolti: unidirezionali, many-to-many e liste ora sono supportate (oracolo in T3) |
