# AsSplitQuery 2.0 — disegno (fase 1)

2026-12-02, ramo `v2-public-api`. Stato: **approvato**; decisioni D1-D5 prese il 02/12 (§12), fase 2 in corso
(piano: [piano.md](piano.md)). Brief: [brief.md](brief.md). Registro delle decisioni del proprietario:
[../decisioni-utente.md](../decisioni-utente.md).

Fonti lette: una valutazione precedente della 1.1.0 (non pubblicata: audit dei punti A1-A10 citati in §3, misure di
una sonda su paging e futures), codice 1.1.0 di questo repository (`6dd37f4`).
Sonda nuova di questa fase (fuori dal repository, in una cartella temporanea: `Probe.csproj`, mapping hbm,
1.000 ordini con set, bag, list, many-to-many, tre livelli, chiave composita, filtro di classe): SQL Server 2022
`localhost` (database `probe_assplit_main`, creato e cancellato dalla sonda) e SQLite su file; **NHibernate 5.7.1 e
5.5.2 con risultati identici**; .NET 10.0.14. Oracolo: lo stesso grafo caricato per lazy load in una sessione nuova
con lo stesso filtro; il confronto è una firma del grafo che conta anche i duplicati nelle bag. Le misure sono di
una corsa su `localhost`: servono a confrontare le vie, non come tempi assoluti.

## In breve

1. **Si può fare con le sole API pubbliche, ed è più semplice della 1.1.0.** Spariscono provider sostitutivo,
   inizializzatore di collezioni, validatore, cache di riflessione, ogni lettura di campi privati e ogni cast a
   persister o factory. Le collezioni le riempie sempre NHibernate, con le sue query.
2. **Algoritmo**: (1) la query dell'utente senza i fetch di collezione, con filtri, ordinamento e paging, restituisce
   le radici; (2) **una query per collezione** (non per catena), filtrata sulle radici caricate, tutte in un solo
   batch di futures. Viaggi: 2 per una pagina (1 + i lotti oltre i 2.000 parametri).
3. **Correzione rispetto al disegno atteso.** «Una query per ramo `FetchMany` con la sua catena» **sbaglia in
   silenzio** in due casi misurati: una bag in mezzo alla catena (elementi duplicati, caso B) e una bag sotto un
   proprietario condiviso fra radici, per esempio `Fetch(o => o.Customer).ThenFetchMany(c => c.Contacts)` (contatti
   duplicati, caso G8 — lo fa anche NHibernate da solo). La query per collezione raggiunge il proprietario dalla
   radice e, per ogni collezione sotto il primo livello, lo interroga come entità a sé: corretta in tutti i casi
   (G9, e la revisione del §14 per i set e le mappe).
4. **Radici come entità, non come id.** Le query dei rami si filtrano con `radici.Contains(x)` sulle entità appena
   caricate: niente metadati per il nome della chiave, niente riordino in memoria (l'ordine è quello SQL della query
   dell'utente), e le **chiavi composite funzionano** (caso R) invece di essere rifiutate.
5. **Superficie nuova**: `AsSplitQuery()` diventa l'ultimo passo e restituisce un oggetto con i soli metodi
   terminali (`ToList`, `ToListAsync`, `First…`, `Single…`, `ToFuture`): nessun operatore LINQ può seguirlo e girare
   in memoria senza che il compilatore lo dica. È un cambio incompatibile con la 1.x, da qui la 2.0.
6. **Un solo punto oltre il LINQ puro** (decisione D3): per interrogare un proprietario come entità serve una sorgente
   `NhQueryable<TOwner>`, che si costruisce con la sessione letta da `DefaultQueryProvider.Session` (classe e
   proprietà pubbliche). Serve per ogni collezione sotto il primo livello; un provider LINQ diverso è rifiutato in
   analisi, per ogni query, con un'eccezione esplicita.
7. **Stima fase 2**: ~7 h d'orologio senza test, ~10,5 h con i test (dettaglio in §10).

## 1. Decisioni dell'utente coperte

| Voce del registro (02/12) | Criterio |
|---|---|
| U1 «rendere sicura l'implementazione di as split query, facendole usare solo api pubbliche di nhibernate (capisco che questo magari voglia dire ribaltare pesantemente quella libreria) in modo da renderla teoricamente molto più robusta a piccole variazioni di nhibernate stesso» | AC5, AC11; §3 (cosa sparisce), §7 (superficie usata), D3 |
| U2 (parafrasi) fare `FetchMany` e `Fetch` liberamente, applicando il paging con `Skip` e `Take`, in qualsiasi query e indipendentemente dal codice che la costruisce, deve essere semplice | AC1, AC2, AC3, AC4, AC7; §2 (API in una riga), AC10 (nessun legame con prodotti specifici) |
| U3 «è e sarà una libreria open» | AC10 |
| U4 test in fase 2 | §10 (P5), §11 |

Assunzione che lega il costruito alle parole: «solo api pubbliche» = tipi e membri `public` di NHibernate usati per lo
scopo per cui sono pubblici, senza riflessione, senza leggere stato interno e senza replicare a mano il caricamento
delle collezioni. `DefaultQueryProvider.Session` è pubblica ma porta a `ISessionImplementor` (`NHibernate.Engine`,
interfaccia SPI): la si passa soltanto al costruttore pubblico di `NhQueryable<T>`, non la si usa. Le alternative
sono in D3 (decisa: si usa, §7).

## 2. API pubblica 2.0

```csharp
var page = await session.Query<Order>()
    .Where(o => o.Code.StartsWith("ORD"))
    .OrderByDescending(o => o.OrderDate).ThenByDescending(o => o.Id)
    .Fetch(o => o.Customer)
    .FetchMany(o => o.Lines).ThenFetchMany(l => l.Components)
    .FetchMany(o => o.Lines).ThenFetch(l => l.Product)
    .FetchMany(o => o.Notes)
    .Skip(50).Take(50)
    .AsSplitQuery()
    .ToListAsync(cancellationToken);

// Totale e pagina in un viaggio, poi i rami nel secondo.
var total = query.ToFutureValue(q => q.LongCount());
var pageF = query.FetchMany(o => o.Lines).Skip(50).Take(50).AsSplitQuery().ToFuture();
var rows = await pageF.GetEnumerableAsync(cancellationToken);
```

| Tipo / metodo | Contratto |
|---|---|
| `NHibernateLinqExtensions.AsSplitQuery<T>(this IQueryable<T>)` → `SplitQuery<T>` | valida la forma subito (eccezione prima di qualsiasi SQL) |
| `SplitQuery<T>.ToList()` / `ToListAsync(ct)` | radici nell'ordine della query, grafo caricato |
| `First`, `FirstOrDefault`, `Single`, `SingleOrDefault` (+ `Async`) | radice con `Take(1)` / `Take(2)`, poi i rami; stessa semantica di LINQ |
| `SplitQuery<T>.ToFuture()` → `SplitFuture<T>` con `GetEnumerable()` / `GetEnumerableAsync(ct)` | la query radice entra subito nel batch di futures della sessione; i rami partono alla prima lettura |

`SplitQuery<T>` non implementa `IQueryable` né `IEnumerable`: un `.Where`, `.Skip` o `.Count()` scritto dopo
`AsSplitQuery()` non compila, invece di finire in LINQ to Objects. Conteggi, `Any`, proiezioni si chiedono alla query
normale. `SplitFuture<T>` è un tipo della libreria e non implementa `IFutureEnumerable<T>`: un membro aggiunto da
NHibernate a quell'interfaccia non può rompere la libreria.

**Cambi incompatibili con la 1.x** (note di migrazione nel README): `AsSplitQuery()` va in fondo, dopo `Skip/Take`;
il risultato non è più `IQueryable<T>`; spariscono `AsSplitQueryOptions` (statico globale, A9) e il ritorno «non
splittato» di conteggi e proiezioni (si fanno sulla query normale).

## 3. Cosa sparisce dalla 1.1.0

| File 1.1.0 | Sorte | Audit risolto |
|---|---|---|
| `SplitQueryProvider`, `Models/SplitQueryable` | via: nessun provider sostitutivo; si usa quello della query dell'utente | A6 (futures, `WithOptions`, provider personalizzati) |
| `CollectionInitializer`, `PersistentCollectionResolver`, `ProcessedEntityStore` | via: le collezioni le inizializza NHibernate | A1, A2, A3 |
| `CollectionFetchValidator`, `EntityMapper`, `EntityTypeResolver`, `ChildQueryBuilder` | via: niente back-reference, niente query sul figlio, niente proxy inizializzati per conoscerne il tipo | A4, A5, A7, A8 |
| `ReflectionCache`, `AsSplitQueryOptions` | via | A9 |
| `SplitQueryExecutor`, `FetchLevelProcessor`, `FetchPathOrganizer` | riscritti: un batch per lotto di radici invece di un viaggio per livello | A10 |
| `FetchPathAnalyzer`, `ExpressionRewriter`, `FetchMethodHelper`, `Models/FetchPath` | tenuti nell'idea, riscritti: validazione della forma + albero dei fetch | — |

## 4. Forme supportate e rifiutate

Analisi della catena di chiamate dalla radice `NhQueryable<T>` fino ad `AsSplitQuery()`, per **lista ammessa**.

| Forma | Esito |
|---|---|
| `Where`, `OrderBy(Descending)`, `ThenBy(Descending)`, `Skip`, `Take`, `Distinct`, in qualsiasi ordine | ammessa: resta nella query radice così com'è, la traduce NHibernate |
| `Fetch`, `FetchMany`, `ThenFetch`, `ThenFetchMany` liberi, anche ripetuti, in qualsiasi punto della catena | ammessi; il selettore deve essere un accesso diretto a una proprietà (NHibernate segue anche i cammini attraverso i componenti: la libreria no) |
| Collezione con `Fetch`/`ThenFetch` invece di `FetchMany`/`ThenFetchMany` | **rifiutata**: NHibernate la metterebbe in join nella query radice, dove il paging la taglia |
| `FetchLazyProperties()` | **rifiutato** come operatore fuori lista |
| Catene solo di reference dalla radice (`Fetch(o => o.Customer).ThenFetch(c => c.Region)`) | restano nella query radice (una reference non moltiplica le righe) |
| Reference sotto una collezione (`FetchMany(o => o.Lines).ThenFetch(l => l.Product)`) | vanno nella query di quella collezione: niente N+1 (A7) |
| Set, bag, list, idbag, many-to-many, collezioni di elementi, mappe, a qualsiasi profondità, anche in alberi e gerarchie di classi | ammesse e provate con l'oracolo (§14); caricate dal fetch di NHibernate (sotto una mappa il `ThenFetch` NHibernate non lo esprime: R7) |
| Chiave composita della radice o di un proprietario sotto il primo livello | ammessa (`Contains` di entità sulle radici, caso R; `Any` con uguaglianza di entità sui proprietari, §14) |
| `WithOptions(...)` (timeout, sola lettura, cache, commento, flush mode) | ammessa: le opzioni stanno sul provider, che la libreria riusa per ogni query (caso J, sola lettura verificata anche sui rami) |
| `Select`, `SelectMany`, `GroupBy`, `Join`, `GroupJoin`, `OfType`, `Cast`, `Concat`, `Union`, `Reverse`, `DefaultIfEmpty`, … | **rifiutata** con `NotSupportedException` che nomina l'operatore |
| `Cacheable()`, `CacheMode()`, `CacheRegion()`, `Timeout()` (obsoleti in NHibernate 5) | ammessi: NHibernate 5 li realizza con `WithOptions` e non compaiono nell'espressione (visto in fase 2: il test del rifiuto non poteva diventare verde) |
| Query da `IStatelessSession` | **rifiutata**: senza mappa d'identità le collezioni caricate dagli archi non arrivano alle radici (aggiunta in fase 2) |
| `WithLock(...)` | **rifiutato** in 2.0 (il lock andrebbe deciso per ogni query dei rami) |
| Catena che non parte da un `NhQueryable` (LINQ to Objects) | **rifiutata** |
| Query su una collezione persistente (`order.Lines.AsQueryable()`, provider con `Collection` non nullo) | **rifiutata**: ogni query costruita su quel provider gira come filtro della collezione (misurato: bag sotto le linee con ogni elemento ripetuto una volta per linea) |
| Provider LINQ che non è `DefaultQueryProvider` (o una sua sottoclasse) | **rifiutata** per ogni query (D3): gli archi sono futures e i proprietari si interrogano con la sessione del provider |

Tutti i rifiuti avvengono in `AsSplitQuery()`, prima di qualsiasi istruzione SQL.

## 5. Algoritmo

1. **Analisi.** Si percorre la catena e si costruisce l'albero dei fetch: ogni nodo è una proprietà (reference o
   collezione, deciso dal metodo usato: `Fetch/ThenFetch` o `FetchMany/ThenFetchMany`) con il lambda originale
   dell'utente. Due catene che passano per la stessa proprietà condividono il nodo (`Lines` usato da tre catene è un
   nodo solo).
2. **Query radice.** L'espressione dell'utente senza i fetch che contengono una collezione: da ogni catena si toglie
   il primo nodo-collezione e tutto ciò che segue, i prefissi di sole reference restano dove sono. Si esegue con il
   provider della query dell'utente (`Provider.CreateQuery<T>`), quindi con le sue opzioni. Risultato: le radici,
   distinte e nell'ordine SQL. Nessuna radice → fine, nessun altro viaggio.
3. **Una query per ogni nodo-collezione C** (un «arco»), costruita sulla stessa sorgente e sullo stesso provider:
   - base: `sorgente.Where(r => lotto.Contains(r))`, dove `lotto` sono le radici del lotto corrente;
   - cammino fino al proprietario di C: `Select(lambda)` per ogni reference, `SelectMany(lambda)` per ogni
     collezione, riusando i lambda dell'utente;
   - se C sta al primo livello, la query è `radici.FetchMany(C)`;
   - altrimenti, di qualsiasi tipo sia C: `Query<TProprietario>.Where(x => cammino.Any(y => y == x)).FetchMany(C)` —
     proprietari distinti per costruzione, e unica sorgente a cui il fetch può agganciarsi (§14); `Any` con
     uguaglianza di entità diventa un `EXISTS` che NHibernate confronta colonna per colonna, quindi vale anche per
     le chiavi composite;
   - in coda, le catene di sole reference sotto C: `.FetchMany(C).ThenFetch(r1)`, `.FetchMany(C).ThenFetch(r2)…`.
4. **Batch.** Le query degli archi di un lotto si registrano come futures e partono in un solo viaggio; i loro
   risultati si scartano (servono gli effetti: entità e collezioni inizializzate nella sessione). Lotto =
   `min(1000, floor(2000 / numero di archi))` radici: al più 1.000 valori per lista `IN` (limite di Oracle) e 2.000
   parametri per comando (SQL Server ne accetta 2.100, misurato: 2.500 → errore, anche quando i parametri sono
   divisi fra due query dello stesso batch, caso M). Il conto vale per radici a chiave semplice: con chiavi
   composite i parametri sono radici × archi × colonne della chiave, e si sommano quelli dei filtri di sessione e
   delle futures dell'utente in attesa (README, «Behaviour Notes»).
5. **Risultato**: la lista delle radici del passo 2. `ToFuture`: il passo 2 è un future registrato subito, i passi
   3-4 partono alla prima lettura. Async: gli stessi passi con `ToListAsync` / `GetEnumerableAsync`.

Viaggi: 1 (radici) + 1 per lotto. Una pagina da 50 con 11 archi: 2 viaggi (G9); 850 radici con 8 archi: 5 viaggi (O2).

### Perché una query per collezione e non per catena

| Caso (pagina da 50, SQL Server) | Esito | Viaggi | Righe | KB |
|---|---|---|---|---|
| B: `FetchMany(Shipments /*bag*/).ThenFetchMany(Packages)` in una query | **duplicati** nella bag (28 radici su 50) | 1 | 157 | 14 |
| C: prima la bag da sola, poi la catena, stesso batch | corretto, ma **solo in quest'ordine** | 1 | 241 | 20 |
| C2: prima la catena, poi la bag | **duplicati** | 1 | 241 | 20 |
| E: bag, poi `SelectMany(o => o.Shipments).FetchMany(Packages)` | corretto in qualsiasi ordine (E2) | 1 | 226 | 12 |
| G8: per catena, grafo profondo con `Fetch(Customer).ThenFetchMany(Contacts /*bag*/)` | **contatti duplicati** (30 radici su 50) | 2 | 2.349 | 234 |
| G7: per arco, tutto con `SelectMany`/`Select` | **contatti duplicati** (proprietario condiviso) | 2 | 3.110 | 166 |
| U1: `Contacts` interrogando i clienti come entità (`Query<Customer>`), dal provider dell'utente | corretto; sola lettura propagata | 2 | 95 | 4 |
| **G9: per arco, proprietario come entità per le non-set sotto il primo livello** | **corretto** | **2** | 3.072 | 164 |

C dipende da come NHibernate chiude il caricamento delle collezioni fra un result set e l'altro del batch: un
comportamento interno, non un contratto. E e G9 non dipendono dall'ordine: ogni query inizializza una sola
collezione e non ne attraversa nessun'altra in fetch.

## 6. Varianti valutate

| Variante | Misura (SQL Server, pagina da 50 salvo nota) | Esito |
|---|---|---|
| V0 Skip/Take sulla query coi fetch | 1 viaggio, radici e figli sbagliati (G0) | è il problema |
| V1 una query con tutti i fetch | `QueryException: Cannot simultaneously fetch multiple bags` con due bag (G1); cartesiano altrimenti | scartata |
| Id della pagina (`GetClassMetadata`), poi per catena (disegno atteso) | 2 viaggi, 2.048 righe, 177 KB (G2); sbaglia sui casi B/G8 | sostituita da entità + per arco |
| Radici come entità, poi per catena | 2 viaggi, 1.998 righe, 177 KB (G3); stessi limiti | sostituita |
| Tutto in un batch, rami filtrati con la query paginata come sottoquery | NHibernate non traduce `Skip/Take` in sottoquery (`ArgumentException` di re-linq, MsSql2008, MsSql2012 e SQLite, casi G4/L) | impossibile |
| Batch fetching pubblico (`batch-size` 50 sul mapping, poi `NHibernateUtil.Initialize`) | 27 viaggi, 1.956 righe, **59 KB** (G5) | non come strategia: dipende dal mapping dell'utente e i viaggi crescono con collezioni × lotti. Da citare nel README come alternativa per chi ha già `batch-size` e rete veloce |
| Conteggio + radici in future, poi rami | 2 viaggi in tutto (G6) | è `ToFuture()` |
| Senza paging, «modo filtro»: rami con lo stesso `Where` dell'utente invece delle radici | 850 radici: 1 viaggio, 2.711 KB, 475 ms (O1) contro 5 viaggi, 2.721 KB, 938 ms (O2) | fuori dalla 2.0 (D4), **possibile evoluzione**: più veloce sui risultati grandi senza paging, ma i rami rivalutano il filtro e non vedono esattamente le radici caricate |
| `Select(reference).Distinct().FetchMany(bag)` al posto del proprietario come entità | corretto in sonda (U2) | scartata: `DISTINCT` collassa i duplicati legittimi di bag di elementi e many-to-many, e fallisce su colonne LOB (`text`, `xml`, CLOB) |

## 7. Semantica garantita e superficie di NHibernate usata

- **Contenuto delle collezioni = NHibernate.** Ogni collezione è caricata dal fetch di NHibernate: `where`,
  `order-by`, filtri di collezione, indici delle liste, many-to-many come nel lazy load. Al primo livello il filtro
  di classe si comporta come NHibernate (5/5, casi T1, T2: zero letture lazy).
- **Eccezione documentata**: sotto il primo livello ogni collezione si carica nella forma «proprietario come
  entità», e il filtro di classe del proprietario si applica a quella query. NHibernate non filtra un reference né
  una collezione col filtro di classe dell'entità a cui puntano, quindi un proprietario nascosto dal filtro può
  essere nel grafo: il cliente cancellato logicamente di un ordine storico, la linea di un altro tenant. Quel
  proprietario non riceve le sue collezioni in fetch: restano lazy e si caricano corrette al primo accesso, una
  query per proprietario (test `OwnerHiddenByItsClassFilterLeavesItsCollectionsToLazyLoading`). Contenuto mai
  sbagliato; con un filtro di cancellazione logica è il caso normale, non un'anomalia. Fino alla revisione del §14
  valeva solo per bag e liste; ora vale per ogni tipo di collezione.
- **Cache di secondo livello delle query**: a query servita dalla cache NHibernate ricostruisce entità e
  collezioni una per una; per quell'esecuzione la promessa «senza N+1» non vale.
- **Sessione**: collezioni già inizializzate (anche modificate e non salvate) restano intatte (K); dopo il
  caricamento la sessione è pulita e il flush non emette istruzioni (Q); niente stato toccato a mano.
- **Ordine delle radici**: quello della query dell'utente in SQL. Senza `OrderBy` l'ordine è quello del database,
  come in NHibernate; con `Skip/Take` serve uno spareggio sulla chiave (si dice nel README, non lo si aggiunge).

Superficie usata (tutta pubblica): `System.Linq.Queryable` ed `Expression`; `NHibernate.Linq`:
`EagerFetchingExtensionMethods` (Fetch*), `LinqExtensionMethods` (`ToFuture`, `ToListAsync`, `FirstAsync`…),
`IFutureEnumerable<T>`, `IQueryProvider.CreateQuery<T>`; `DefaultQueryProvider` (il tipo, per ogni query;
`Session` per il controllo della sessione stateless, letta quindi per ogni query, e per la forma «proprietario come
entità»; `Collection` per rifiutare le query su una collezione) e il costruttore
`NhQueryable<T>(ISessionImplementor)`. Nessun `NHibernate.Impl`,
`NHibernate.Persister`, nessuna `PersistenceContext`, nessuna riflessione.

**Il punto più vicino agli interni, e perché lo si accetta (D3, deciso il 2026-12-02).** `DefaultQueryProvider.Session`
è l'unico contatto che non è LINQ pubblico: richiede che il provider della query sia il `DefaultQueryProvider` di
NHibernate (o una sua sottoclasse) e restituisce un `ISessionImplementor`, interfaccia SPI. Lo si accetta perché:
tipo e proprietà sono pubblici e stabili da NHibernate 3; la sessione non si usa, si passa soltanto al costruttore
pubblico `NhQueryable<T>(ISessionImplementor)`, la stessa via che percorre `session.Query<T>()`, e se ne controlla
solo il tipo (sessione stateless); l'alternativa senza sessione (`DISTINCT`, §6) dà risultati sbagliati in
silenzio, quella con un parametro esplicito complica l'API per tutti. Se il provider della query non è un
`DefaultQueryProvider`, `AsSplitQuery()` solleva una `NotSupportedException` che lo nomina. Una guardia
(`PublicSurfaceGuardTests`) cerca nel sorgente gli spazi dei nomi vietati e le forme usuali di riflessione per nome:
coglie le scritture ovvie, non ogni aggiramento, e non sostituisce la revisione.

## 8. Piattaforma

- **NHibernate**: la sonda dà gli stessi risultati su 5.5.2 e 5.7.1. Proposta: dipendenza del pacchetto
  `NHibernate >= 5.5.2` (invariata), suite su 5.7.1 con una seconda esecuzione su 5.5.2 (proprietà MSBuild
  `NHibernateVersion`).
- **.NET**: il supporto di .NET 8 è finito il 10/11/2026; .NET 10 è la LTS corrente. Una libreria `net8.0` gira su
  .NET 8, 9 e 10 senza cambi, e la libreria non usa API nuove. Deciso (D2): pacchetto `net8.0` (copertura più
  ampia), test su `net10.0`, `NHibernate >= 5.5.2`. Scartato per ora `netstandard2.0` (utenti NHibernate su .NET
  Framework).

## 9. Rischi

| # | Rischio | Mitigazione |
|---|---|---|
| R1 | Una versione futura di NHibernate traduce diversamente `SelectMany` + `FetchMany` o `Contains` di entità | è LINQ pubblico, documentato; la suite con oracolo lo vedrebbe; due versioni NHibernate in prova |
| R2 | `DefaultQueryProvider.Session` cambia o il provider è personalizzato | rifiuto esplicito in analisi per ogni provider che non sia `DefaultQueryProvider` (D3) |
| R3 | Volumi grandi senza paging: 1 + N lotti di viaggi | lotti grandi (fino a 1.000 radici); modo filtro in D4 se servirà |
| R4 | Coerenza fra radici e rami sotto READ COMMITTED (scritture concorrenti fra i due viaggi) | come il lazy load e la 1.x; una radice cancellata nel frattempo resta senza collezione in fetch → lazy |
| R5 | Opzione `SetCacheable` con fetch: in cache NHibernate salva gli id, non le collezioni | comportamento di NHibernate con qualsiasi fetch; nota nel README |
| R6 | Proprietario con chiave composita sotto il primo livello, in forma «proprietario come entità» | chiuso (§14): con `Contains` SQL Server rifiutava `(A, B) in (sottoquery)`; con `Any` e uguaglianza di entità passa su SQL Server e SQLite (`CompositeKeyOwnerUnderAReference`) |
| R7 | Mappe (`IDictionary`) oltre il primo livello | non esprimibili con `ThenFetch`; si documentano come limite |

## 10. Fase 2: passi e stima

Stima = stima umana / 3. Il fatto della fase 1 è misurato sull'orologio (05:01-05:30, ~0,5 h).

| Passo | Umano | Orologio |
|---|---|---|
| P1 Pulizia 1.x, tipi `SplitQuery<T>` / `SplitFuture<T>`, progetto (NHibernate di prova 5.7.1) | 2 h | 0,7 h |
| P2 Analisi: lista ammessa e albero dei fetch | 4 h | 1,3 h |
| P3 Costruzione delle query: radice, archi, proprietario come entità, reference sotto le collezioni | 6 h | 2 h |
| P4 Esecuzione: sincrona, async, future, lotti | 4 h | 1,3 h |
| P5 *Se scelti*: test con oracolo (SQLite + SQL Server, casi del brief, due versioni NHibernate) | 10 h | 3,3 h |
| P6 Documentazione: README, EXAMPLES, CHANGELOG, migrazione 1.x → 2.0, descrizione del pacchetto | 3 h | 1 h |
| P7 Verifica sul percorso vero (la sonda rifatta sulla libreria) e misure finali byte/viaggi | 2 h | 0,7 h |
| **Totale fase 2** | 21 h / 31 h | **~7 h senza test / ~10,3 h con test** |

Effort intero: ~7,5 h senza test; **~11 h con test** (scelti: D1).

## 11. Criteri di accettazione

- **AC1** Con qualsiasi combinazione di `Fetch/FetchMany/ThenFetch/ThenFetchMany` e `Where/OrderBy/Skip/Take` sulle
  radici, il risultato contiene esattamente le radici, nell'ordine, della stessa query senza fetch.
- **AC2** Ogni collezione caricata, a ogni profondità (set, bag, list, idbag, many-to-many, elementi), è uguale a
  quella del lazy load di NHibernate, duplicati compresi: nessun figlio o nipote perso, nessuno in più.
- **AC3** Ogni collezione si carica con una query propria: nessun prodotto fra collezioni sorelle.
- **AC4** Viaggi = 1 + numero di lotti, indipendente dal numero di radici, figli e reference sotto le collezioni;
  unica eccezione i proprietari nascosti da un filtro di classe (§7).
- **AC5** Nessuna riflessione su tipi di NHibernate; nessun uso di `NHibernate.Impl`, `NHibernate.Persister`,
  `NHibernate.Engine` salvo il passaggio di `ISessionImplementor` descritto in §7 (D3).
- **AC6** Ogni forma non ammessa (§4) solleva `NotSupportedException` con l'operatore nel messaggio, prima di
  qualsiasi SQL.
- **AC7** `ToFuture` mette la query radice nel batch della sessione (conteggio + radici in un viaggio); le varianti
  async non bloccano; le opzioni di `WithOptions` valgono per tutte le query.
- **AC8** Collezioni già inizializzate restano intatte; il flush dopo il caricamento non emette istruzioni.
- **AC9** Oltre 1.000 radici nessun comando supera 2.000 parametri né 1.000 valori in una lista.
- **AC10** Codice, README e metadati del pacchetto non nominano prodotti o clienti specifici.
- **AC11** Gli stessi risultati su NHibernate 5.5.2 e 5.7.1, SQLite e SQL Server.

## 12. Decisioni

| # | Domanda | Esito (2026-12-02) |
|---|---|---|
| D1 | Test sì/no (TDD) per la fase 2 | **sì** (registro U4): oracolo per ogni forma supportata, un test per ogni forma rifiutata |
| D2 | Target del pacchetto: `net8.0` o anche `netstandard2.0` | `net8.0`, test su `net10.0`, `NHibernate >= 5.5.2` |
| D3 | Forma «proprietario come entità»: (a) sessione da `DefaultQueryProvider.Session`; (b) parametro esplicito `AsSplitQuery(session)`; (c) rifiutare le bag/liste sotto il primo livello | (a), con eccezione esplicita se il provider non è un `DefaultQueryProvider` (§7) |
| D4 | Modo filtro per le query senza paging (1 viaggio invece di 1 + lotti) | fuori dalla 2.0; possibile evoluzione (§6, misura O1/O2) |
| D5 | `backlog/tasks/task-3` (convenzione sui test per CLAUDE.md e documentazione) | resta un task a parte, fuori da questo lavoro |
| D6 | Set e mappe sotto il primo livello: lungo il cammino o «proprietario come entità» | sempre «proprietario come entità» (§14) |
| D7 | Query su una collezione persistente | rifiutata |
| D8 | Proprietario a chiave composita sotto il primo livello | supportato con `Any` e uguaglianza di entità |
| D9 | Soglia dei parametri con chiavi composite; manopola `maxParametersPerTrip` | solo documentazione in 2.0; la manopola è una proposta per una 2.1 |

## 13. Assunzioni

| # | Assunzione | Stato |
|---|---|---|
| H1 | Il comportamento misurato su `localhost` vale su altri database relazionali supportati da NHibernate | verificato SQL Server 2022 e SQLite; Oracle/PostgreSQL non provati (il limite 1.000 di Oracle è da documentazione) |
| H2 | `SelectMany` + `FetchMany` e `Contains` di entità restano tradotti come oggi nelle 5.x | verificato 5.5.2 e 5.7.1 |
| H3 | Gli utenti mettono `Skip/Take` con un ordinamento deterministico | non verificabile dalla libreria; README |
| H4 | `NhQueryable<T>(ISessionImplementor)` costruito sulla sessione dell'utente e passato al suo provider mantiene le opzioni | verificato per `SetReadOnly` (U1) |

## 14. Revisione avversaria e correzioni

Una revisione per lettura del ramo ha trovato forme accettate che sbagliavano in silenzio. Ognuna è stata
riprodotta con un test prima della correzione.

| Punto | Misura | Correzione |
|---|---|---|
| Collezione con `Fetch`/`ThenFetch` | accettata, trattata da reference, lasciata in join nella query radice | rifiuto in analisi (`CollectionFetchedAsAReferenceIsRefused`) |
| Set sotto il primo livello in un albero (`Children.Children`) o dichiarato su una classe base comune a radice e proprietario | nipoti mai caricati, senza errore: NHibernate aggancia il fetch alla prima sorgente di tipo compatibile, la radice, e lo scarta perché non è selezionata | forma «proprietario come entità» per ogni collezione sotto il primo livello (D6) |
| Mappa sotto un reference condiviso | mai caricata, senza errore (trovata dal test nuovo `EveryCollectionKindUnderASharedReference` mentre si provava una regola mirata ai soli tipi ripetuti nel cammino) | stessa correzione: per questo la regola mirata è stata scartata |
| `Single()` dopo un `Take(1)` dell'utente | `InvalidOperationException`: NHibernate tiene solo l'ultimo `Take` | con un `Take` dell'utente i metodi a risultato singolo non ne aggiungono un altro |
| Query su una collezione persistente | gira come filtro della collezione; la bag sotto riceve ogni elemento una volta per elemento della collezione | rifiuto (D7) |
| Proprietario a chiave composita sotto il primo livello | errore SQL su SQL Server dopo la query radice | `Any` con uguaglianza di entità (D8) |
| Provider LINQ diverso, fetch di solo primo livello | radice eseguita, poi errore alla registrazione dei futures | rifiuto in analisi per ogni query |
| `FetchLazyProperties()` | `ArgumentOutOfRangeException` | rifiuto come operatore fuori lista |

Il modello di prova contiene ora un albero (set e bag di figli), una gerarchia a tabella unica con la collezione
sulla base, un proprietario a chiave composta raggiunto da un reference, set sotto reference e sotto many-to-many,
ogni tipo di collezione sotto un reference condiviso, la stessa collezione raggiunta da due cammini, due catene di
reference sotto una collezione. Limiti dell'evidenza: AC3 si misura sul numero di istruzioni, non sulle righe; AC11
(SQL Server, NHibernate 5.5.2) si prova con esecuzioni manuali della suite, il repository non ha CI.
