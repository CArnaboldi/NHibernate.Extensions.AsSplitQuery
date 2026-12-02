---
id: TASK-4
title: 'AsSplitQuery 2.0: riscrittura con sole API pubbliche di NHibernate'
status: Brainstorming
assignee: []
created_date: '2026-12-02 04:27'
labels: []
dependencies: []
references:
  - docs/v2/brief.md
  - docs/v2/disegno.md
  - docs/decisioni-utente.md
---

## Description

<!-- SECTION:DESCRIPTION:BEGIN -->
Riscrivere la libreria con sole API pubbliche di NHibernate: Fetch/FetchMany/ThenFetch/ThenFetchMany liberi con Where/OrderBy/Skip/Take sulle radici, nessun figlio perso, niente cartesiano fra collezioni sorelle, niente N+1. Decisioni dell'utente U1-U3 in docs/decisioni-utente.md. Fase 1 (disegno) in docs/v2/disegno.md; fase 2 (implementazione) dopo la scelta dei test e il via.
<!-- SECTION:DESCRIPTION:END -->
