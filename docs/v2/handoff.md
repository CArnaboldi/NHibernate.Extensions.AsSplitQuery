# AsSplitQuery 2.0 — handoff

Stato al 2026-12-02 17:10, ramo `v2-public-api` (pushato). Documenti: [brief](brief.md), [disegno](disegno.md)
(§14: revisione e correzioni), [piano](piano.md), [decisioni](../decisioni-utente.md), diario in
`docs/session-diary.md`.

## Fatto

- Libreria riscritta sulle sole API pubbliche di NHibernate (piano T1–T7): `AsSplitQuery()` in coda,
  `SplitQuery<T>` con `ToList`, `First`, `Single`, varianti `OrDefault` e async, `ToFuture`.
- Giro di correzioni dopo la revisione avversaria (disegno §14): ogni collezione sotto il primo livello si carica
  interrogando i proprietari come entità; filtro dei proprietari con `Any` e uguaglianza di entità (chiavi composite
  anche su SQL Server); rifiutate prima di ogni SQL le collezioni con `Fetch`/`ThenFetch`, le query su una
  collezione, `FetchLazyProperties`, ogni provider LINQ diverso da quello di NHibernate; `Single`/`First` rispettano
  il `Take` dell'utente.
- Suite di 71 test, verde su SQLite e SQL Server, con NHibernate 5.7.1 e 5.5.2.

## Cambio di comportamento da guardare in revisione

Sotto il primo livello, un proprietario nascosto dal proprio filtro di classe (il cliente cancellato logicamente di
un ordine storico, la linea di un altro tenant) lascia lazy le sue collezioni **di ogni tipo**: prima valeva solo per
bag e liste, i set e le mappe seguivano il cammino. Il contenuto resta giusto; il costo è una query per proprietario
nascosto. Il cammino è stato tolto perché NHibernate vi scartava in silenzio i fetch di alberi, gerarchie e mappe
sotto un reference. Scritto nel README («Behaviour Notes») e fissato dal test
`OwnerHiddenByItsClassFilterLeavesItsCollectionsToLazyLoading`.

## Test

- **Aggiunti (16)**: `CollectionFetchedAsAReferenceIsRefused` (2 casi), `FetchLazyPropertiesIsRefused`,
  `QueryOnACollectionIsRefused`, `SingleKeepsTheTakeOfTheCaller`, `SelfReferencingSetsAtEveryLevel`,
  `SetDeclaredOnABaseClassSharedWithTheRoots`, `OwnerHiddenByItsClassFilterLeavesItsCollectionsToLazyLoading`, gli 8
  di `PathShapeTests`. Ognuno visto rosso: prima del codice, o con le rotture S1–S4 annotate nel diario.
- **Adattati (3)**: `TenantFilterMatchesLazyLoad` (ora al primo livello: il caso profondo è il test sul filtro qui
  sopra); `OwnerQueryNeedsTheDefaultProvider` → `OtherLinqProviderIsRefused` (un fetch di solo primo livello, rifiutato
  in analisi); `PublicSurfaceGuardTests` (più forme di riflessione cercate).
- **Tolti**: nessuno.

## Limiti noti (anche nel README)

1. Proprietari nascosti dal proprio filtro di classe: collezioni lazy (sopra).
2. Parametri per viaggio: il lotto conta le radici; con chiavi composite servono pagine ≤ 2.000 ÷ (collezioni ×
   colonne della chiave) su SQL Server; i parametri dei filtri di sessione e delle futures dell'utente si sommano.
3. Query servita dalla cache di secondo livello: NHibernate ricostruisce le collezioni una per una.
4. Avvisi NU1902/NU1903 su una dipendenza transitiva del solo progetto di test.
5. AC3 (nessun prodotto fra sorelle) è misurato in istruzioni, non in righe; SQL Server e 5.5.2 sono esecuzioni
   manuali, il repository non ha CI.

## Proposte per una 2.1

- `AsSplitQuery(maxParametersPerTrip: …)`: il tetto di 2.000 parametri regolabile, per lasciare margine ai filtri o
  per fare meno viaggi su database che reggono lotti più grandi.
- Rimisurare la tabella «Round Trips and Rows» del README con la forma uniforme (i viaggi non cambiano per
  costruzione, le righe sono dello stesso ordine).

## Per l'utente

- Revisione del ramo, con attenzione al cambio di comportamento qui sopra; poi merge su `main`.
- Cancellare `tests/NHibernate.Extensions.AsSplitQuery.Tests/ScratchProbe.cs`: file di sonda vuoto, non tracciato
  (la sessione non aveva il permesso di cancellare file).
- Tag `v2.0.0`, data nel CHANGELOG, pubblicazione NuGet: restano all'utente.
- TASK-4 → Done dopo il merge; TASK-3 resta separato.
