# NHibernate.Extensions.AsSplitQuery

NuGet library that prevents cartesian explosion in NHibernate LINQ queries by splitting collection loading into separate database queries, similar to EF Core's `AsSplitQuery()`.

## 1. Project Scope

**This project:** `C:\Progetti.GIT\CArnaboldi\NHibernate.Extensions.AsSplitQuery` — C# .NET 8.0 library, xUnit tests, NuGet package

This is a **single-repo, single-purpose** open-source library. No related repositories.

---

## 2. Related Documentation

### Project Architecture
- [README.md](README.md) — features, installation, usage examples
- [docs/EXAMPLES.md](docs/EXAMPLES.md) — detailed usage examples

### Publishing
- [docs/QUICK_PUBLISH.md](docs/QUICK_PUBLISH.md) — quick publish reference
- [docs/BUILD_AND_PUBLISH.md](docs/BUILD_AND_PUBLISH.md) — full build and publish guide
- [docs/PUBLISHING.md](docs/PUBLISHING.md) — NuGet publishing details
- [docs/RELEASE_SUMMARY.md](docs/RELEASE_SUMMARY.md) — release summary
- [docs/CHANGELOG.md](docs/CHANGELOG.md) — changelog

**Rule:** After every workflow substep (brainstorming, planning, execution), immediately update the backlog task: `task_edit` with status change AND `addReferences` for any produced documents. This is mandatory, not optional.

---

## 3. Workflow (MANDATORY)

### Task Tracking (Backlog.md)

Tasks are managed via Backlog.md MCP server. Task files live in `backlog/tasks/`.

| Action | Tool |
|--------|------|
| List | `task_list` |
| View | `task_view` |
| Create | `task_create` |
| Update | `task_edit` |
| Archive | `task_complete` |

### Task Lifecycle (MANDATORY)

Every task follows this status flow. **No status may be skipped silently.**

```
Todo → Brainstorming → Planning → In Progress → Review → Done
```

| From → To | Trigger | Required Actions |
|-----------|---------|-----------------|
| Todo → Brainstorming | Task picked up | `task_edit` status to `Brainstorming`; invoke `superpowers:brainstorming` |
| Brainstorming → Planning | Spec approved by user | `task_edit` status to `Planning` + `addReferences` with spec doc path; invoke `superpowers:writing-plans` |
| Planning → In Progress | Plan written | `task_edit` status to `In Progress` + `addReferences` with plan doc path; execute plan via `superpowers:executing-plans` or `superpowers:subagent-driven-development` |
| In Progress → Review | Code complete + verification passes | `task_edit` status to `Review`; invoke `superpowers:verification-before-completion` then `code-review:code-review` |
| Review → Done | Code review passes + user commits | `task_edit` status to `Done`; `task_complete` to archive |

**Hard rule:** All code changes must result from a written plan unless the user explicitly says otherwise.

#### Exceptions

- **Trivial tasks** (typo, config tweak, rename): may skip brainstorm/plan (`Todo` → `In Progress` → `Done`). The task description **must** note: "trivial — skipping brainstorm/plan".
- **Bug fixes**: first-shot fix attempt allowed without full flow. If the first fix fails, the task **must** enter `Brainstorming` and follow the full lifecycle.

#### Mandatory Task Updates

After **every** substep:
1. Update task status via `task_edit`
2. Add references to any produced documents (`addReferences`)
3. Never proceed to the next substep without updating the task first

### Supporting Tools

- **Code Review** (`code-review:code-review`): review staged changes BEFORE user commits.
- **Context7**: `resolve-library-id` + `query-docs` for up-to-date library docs. Always check before assuming library APIs.
- **Debugging**: `superpowers:systematic-debugging` for any failures.
- **TDD**: `superpowers:test-driven-development` when applicable.

---

## 4. Coding Standards (MANDATORY)

### Core Principles

- **Single responsibility**: every method does exactly one thing. If describable as "X and Y", split it.
- **Clear naming over comments**: method and variable names must make purpose self-evident.
- **DRY**: extract shared logic into well-named helpers. Never duplicate code across methods or files.
- **Short methods**: public methods orchestrate via well-named private methods; private methods contain the logic.
- **Proactive refactoring**: when a class or file grows unwieldy, suggest splitting to the user. Don't wait to be asked.
- **No shortcuts**: no TODO hacks, no "temporary" workarounds left in place, no skipped edge cases.
- **Match existing patterns**: before writing new code, study the file and module conventions. Follow them.

### Code Quality Checks

- **Before writing**: understand the existing patterns in the file/module. Match naming, structure, and style.
- **After writing**: re-read your changes. Ask: "Can I extract a well-named method here?" and "Is there duplication I should eliminate?"
- **Respect architecture**: follow the project's established patterns for file organization, layering, and data flow.

### Language-Specific

- **C#**: prefer `readonly` fields, use nullable reference types.
- **Naming**: PascalCase for public/internal methods. **Private methods use `_camelCase`** (e.g., `_buildFetchPath`, `_hydrateCollections`). Private fields use `_camelCase`. Local variables use `camelCase`.

---

## 5. Session Protocol

### Starting Work

1. `task_list` — find available work
2. `task_view` — review task details and references
3. Determine task type:
   - **Trivial**: note "trivial — skipping brainstorm/plan" in task, set status to `In Progress`, do the work
   - **Bug fix**: attempt first-shot fix. If it fails → set status to `Brainstorming`, follow full lifecycle
   - **All other tasks**: set status to `Brainstorming`, invoke `superpowers:brainstorming`
4. Follow the Task Lifecycle (Section 3) — update task status and references after every substep

### During Development

- Execute the written plan step by step
- Use Context7 for library documentation lookups
- Use `superpowers:systematic-debugging` for any failures

### Completing Work

1. `superpowers:verification-before-completion` — verify everything works
2. Run tests / build — confirm all pass
3. `git status` / `git diff` — present changes to user
4. `task_edit` status to `Review`
5. Invoke `code-review:code-review` for staged changes
6. **Wait for user to commit and confirm** — do NOT proceed until user confirms
7. After user confirms: `task_edit` status to `Done`, then `task_complete` to archive
8. Remind user to `git push` when ready

### Git Policy — HARD RULES

- Committing is allowed in this repo (granted 2026-08-28; the hook allowlist carries the path)
- Review `git status` and `git diff --staged` and stage deliberately — never blind `git add -A`
- Present the change set before pushing, and wait for the user to ask for the push
- `git push --force`, `git commit --amend` and remote modification stay blocked everywhere

---

## 6. Build & Dev Commands

### Build

```bash
dotnet build
```

### Test

```bash
dotnet test
```

### Pack (NuGet)

```bash
dotnet pack -c Release
```

---

## 7. Environment Notes

- **Shell**: Git Bash (Unix). NEVER use `nul` — always use `/dev/null`.
- **Platform**: Windows with Unix-style paths in shell commands.
- **Target framework**: net8.0 (library), net10.0 (tests); NHibernate 5.7.1 in tests, `-p:NHibernateVersion=5.5.2` for the oldest supported
- **Test framework**: xUnit + FluentAssertions
- **Test DB**: SQLite temporary file by default; SQL Server when `ASSPLIT_TEST_SQLSERVER` holds a connection string to `master` (database `probe_assplit_t…`, dropped at the end)

---

## 8. Session Diary (MANDATORY)

**Every session must maintain a diary file** at `docs/session-diary.md`. This file tracks what was done, decisions taken, issues encountered, and outcomes — providing a complete audit trail for the user to review.

### Rules

- **Start of session**: Add a new dated section header (e.g., `## 2026-03-12 — Night session`)
- **During work**: Log each significant action, decision, or issue as it happens
- **Format**: Timestamped bullet points with context — what, why, outcome
- **Include**: task IDs, file paths, test results (pass/fail counts), errors encountered, debugging steps, architectural decisions and their rationale
- **Never skip logging**: even failed attempts and dead ends are valuable context
- **On completion**: summarize what was accomplished and what's left

The diary serves **both the user and the AI agent**:
- **For the user**: understand what happened while away, review decisions, catch up quickly
- **For the agent**: reference past attempts, avoid repeating failed approaches, recall context after compaction or across sessions. When stuck, **check the diary first** — the answer may already be there from a previous attempt.

Write it as if briefing a colleague who needs to pick up where you left off.

<CRITICAL_INSTRUCTION>

## BACKLOG WORKFLOW INSTRUCTIONS

This project uses Backlog.md MCP for all task and project management activities.

**CRITICAL GUIDANCE**

- If your client supports MCP resources, read `backlog://workflow/overview` to understand when and how to use Backlog for this project.
- If your client only supports tools or the above request fails, call `backlog.get_workflow_overview()` tool to load the tool-oriented overview (it lists the matching guide tools).

- **First time working here?** Read the overview resource IMMEDIATELY to learn the workflow
- **Already familiar?** You should have the overview cached ("## Backlog.md Overview (MCP)")
- **When to read it**: BEFORE creating tasks, or when you're unsure whether to track work

These guides cover:
- Decision framework for when to create tasks
- Search-first workflow to avoid duplicates
- Links to detailed guides for task creation, execution, and finalization
- MCP tools reference

You MUST read the overview resource to understand the complete workflow. The information is NOT summarized here.

</CRITICAL_INSTRUCTION>
