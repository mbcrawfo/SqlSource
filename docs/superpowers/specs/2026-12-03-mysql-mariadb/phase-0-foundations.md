# Phase 0 - foundations

Part of the [MySQL and MariaDB epic](../2026-12-03-mysql-mariadb-epic-design.md).  Read the outline first: its decisions and its rules for a sub-phase apply here.  Ids such as G4 and T1 are rows of the [audit](audit.md).

This phase adds no engine.  It makes the repository ready for a third and fourth one: each place that assumed two engines either fails the build when an engine is added or reads its answer from the engine, the local validation and CI have room, and the research is checked on the versions the epic supports.

**Every sub-phase that changes code changes no behaviour a user can see**, and its tests show that: the golden files, the recorded fixtures and the sidecars do not change.  0-1a, 0-1b and 0-1c change no code.

**Each sub-phase has a spec of its own**, written from the code on 2026-12-03 and checked against its neighbours.  The spec is what an agent session plans from; this page says only what each is for and how they depend on each other.

| Unit | What is true when it is done | Closes | Needs | Merges after |
|----|----|----|----|----|
| [0-1a](../2026-12-03-mysql-mariadb-0-1a-verify-describer-findings-design.md) | The image and driver pins are chosen and accepted by the owner; a prepare runs nothing, its metadata can be read from the driver, and open and errors behave as the research says, measured on the pins | | | |
| [0-1b](../2026-12-03-mysql-mariadb-0-1b-verify-generator-findings-design.md) | The lowest `MySqlConnector` the generator supports is proposed; what generated code reads, binds, batches and sets is measured | measures G18 | 0-1a | |
| [0-1c](../2026-12-03-mysql-mariadb-0-1c-verify-types-origins-nullability-design.md) | Both nullability probe sets are written again and kept; types, origins, parameter types and view definitions are measured | | 0-1a | |
| [0-2](../2026-12-03-mysql-mariadb-0-2-sidecar-types-and-typing-design.md) | A new engine or sidecar type cannot leave the reader, writer, comparer, typer, describer revision or type-map check on another engine's answer | G4-G11, G15, T7-T9 | | |
| [0-3](../2026-12-03-mysql-mariadb-0-3-engine-keyed-rules-design.md) | The places that answer "SQL Server, or else PostgreSQL" ask a rule keyed by the engine or the dialect, and a test fails on a new raw comparison with an engine | G1-G3, G12, G13, G16, G17 | 0-2, 0-4a | |
| [0-4a](../2026-12-03-mysql-mariadb-0-4a-dialect-options-reach-the-describer-design.md) | A file's whole dialect choice, with its options, reaches the plan, the describe request, the bundle and the renaming, and is in the query's hash | T1-T3 | | |
| [0-4b](../2026-12-03-mysql-mariadb-0-4b-no-list-of-two-describers-design.md) | Shared tool code holds no list of the two describers; a floor may have a minor; `docs/architecture/tool.md` has "Adding a describer" | T5, T6, T10, T14 | 0-4a | |
| [0-5](../2026-12-03-mysql-mariadb-0-5-validation-scopes-design.md) | `pre-commit-validation.sh` and the recording scripts run an engine's work only when the change can reach it, for any number of engines | T11, T13 | | |
| [0-6](../2026-12-03-mysql-mariadb-0-6-ci-ten-jobs-design.md) | A pull request's run and the nightly run each start at most ten jobs together, with every test of today still run | | 0-5 | |
| [0-7a](../2026-12-03-mysql-mariadb-0-7a-image-registry-design.md) | Every pinned image is named in one registry that the harness, the scripts and a test read; root `AGENTS.md` rule 5 names it in place of the lists | | 0-5, 0-6 | |
| [0-7b](../2026-12-03-mysql-mariadb-0-7b-agents-room-design.md) | The `AGENTS.md` files the epic adds rules to have room, with no rule dropped | | 0-2, 0-3, 0-4a, 0-4b, 0-5, 0-6 | |

## What the specs changed from the first briefs

The specs were written after the briefs and from the code, and they corrected the briefs in these places.  The spec is right in each.

- **0-2.**  The sidecar reader and `DescriberRevisions.Of` read an engine's name from a file, so they cannot throw for a name they do not know: the name is resolved to a closed set with a named "other", and only an unnamed member throws.  The contiguity test for `DatabaseEngine` exists already.  `SidecarChecker.HasTypeMap` reading `SqlDescribableDialects` makes `SQLSRC243` unreachable; the spec keeps the diagnostic, and whether to retire it is the owner's.
- **0-3.**  A `[Flags]` enum cannot be held by the exhaustive-switch analyzer, so the switches are over `DatabaseEngine` and a test catches a `ConverterTargets` bit no engine owns.  It needs 0-2 merged, not only ordered before it.
- **0-4a.**  `PlannedDatabase` keeps a bare dialect: options are one file's, and two files of one database may rightly differ in `version=`.  Each describe request carries its own file's choice.  The options enter the query's hash, `version=` included, and a file with no options hashes as today.
- **0-4a, after the review of 2026-12-04.**  The parse results and the plan keep no bare `Dialect` beside the choice, and the four methods that hash or write a dialect refuse a bare one at compile time: an implicit conversion would otherwise let every existing call drop the options with nothing failing.
- **0-5, after the review.**  Replayed over the last 300 commits, the narrowing changes the outcome for two.  Most changes touch shared code, which still starts every engine; whether it should is an open decision of the owner's.
- **0-5.**  `SqlServerStart.cs` stays `all`: it also declares the types PostgreSQL's containers start through.  Two paths in the script's package check name PostgreSQL's example and bundle and stay.  `describe-end-to-end.sh` takes engines as arguments.
- **0-6.**  Seven jobs start together in each workflow until 1-3b adds the family's; the spec gives each job's expected mean and worst from thirty real runs.  After the reviews: the 20-minute ceiling is a target judged on the mean of `main`'s runs (the owner's ruling), a job's timeout only stops a hang, each image pull has a step timeout, and times are compared as means read from `main`'s runs, since a unit merges at its first green run.
- **0-7a.**  No test read the READMEs' image lists before; one is added.  The registry's version field is the whole text the server reports, with no cut.
- **0-7b** measures its files after every other unit of the phase that edits them, so it merges last.
- **"Needs", not "After" (0-3, 0-4b, 0-7b).**  The manager starts a unit as soon as its needs have merged, whatever it merges after; each of these reads what another unit left before it plans.
- **0-1b no longer waits for the owner.**  It merges when measured; the driver's floor is accepted before 3-5.

## Units that were split

0-1, 0-4 and 0-7 of the first plan were each more than one agent session, and are 0-1a to 0-1c, 0-4a and 0-4b, 0-7a and 0-7b.
