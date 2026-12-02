# AsSplitQuery 2.0 — handoff

Stato al 2026-12-02 06:05, ramo `v2-public-api` (pushato). Documenti: [brief](brief.md), [disegno](disegno.md),
[piano](piano.md), [decisioni](../decisioni-utente.md), diario in `docs/session-diary.md`.

## Fatto

- Libreria riscritta sulle sole API pubbliche di NHibernate (piano T1–T7, tutti chiusi): `AsSplitQuery()` in coda,
  `SplitQuery<T>` con `ToList`, `First`, `Single`, varianti `OrDefault` e async, `ToFuture`.
- Suite di 55 test, verde su SQLite (NHibernate 5.7.1 e 5.5.2) e su SQL Server.
- Documentazione e metadati del pacchetto a 2.0.0; `dotnet pack -c Release` riuscito.
- TASK-4 in Review.

## Misure (SQL Server, 1.000 ordini, 11 collezioni)

| Query | Viaggi | Righe | Dati |
|---|---|---|---|
| Pagina da 50, grafo intero | 2 | 2.703 | 143 KB |
| Conteggio + pagina da 50, due collezioni, `ToFuture` | 2 | 363 | 23 KB |
| 1.000 radici, grafo intero, senza paging | 7 | 55.419 | 2,9 MB |

## Test

- **Aggiunti o adattati: 55.** Oracolo (grafo = lazy load, duplicati compresi, nessuna SQL nella visita) per ogni
  forma supportata; un test per forma rifiutata; modi di esecuzione; semantica di sessione; guardia sul sorgente.
- **Tolti: 44 test 1.x**, che provavano interni rimossi o rifiuti non più validi; mappatura nella tabella del piano.
- Ogni test visto rosso sull'asserzione: prima del codice, o con una rottura minima annotata nel diario.

## Limiti noti (anche nel README)

1. Bag o lista sotto le radici: proprietari interrogati con una sorgente costruita su `DefaultQueryProvider.Session`;
   con un altro provider LINQ la forma è rifiutata.
2. Un proprietario nascosto dal proprio filtro di classe non riceve quella collezione eagerly: la carica lazy, giusta.
3. Radici con chiave composta: un parametro per colonna, pagine molto grandi possono superare il limite di SQL Server.
4. Avvisi NU1902/NU1903 su una dipendenza transitiva del solo progetto di test.

## Per l'utente

- Revisione del ramo (`code-review` o revisione avversaria), poi merge su `main`.
- Tag `v2.0.0`, data nel CHANGELOG, pubblicazione NuGet: restano all'utente.
- TASK-4 → Done dopo il merge; TASK-3 resta separato.
