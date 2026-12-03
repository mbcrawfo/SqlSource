# TD-0135 items 1, 4, 12, 14 to 17: the database tests' copies

**Goal:** the database tests stop copying the batch tests' notes helpers, the generator's chunk size, the `SyncAsync` projects' calls and pair verdict, driver-free SQL of the floor projects and the seed's accounts, and stop suppressing CA2100 by attribute, so that a change to one of them reaches every test that depends on it.

**Spec:** items 1, 4, 12, 14, 15, 16 and 17 of `docs/tech-debt/TD-0135-duplicated-test-code-and-tests-that-check-less-than-they-said.md`, with its proposed fix.  `tests/DatabaseTests/QueryMethodAllocation/` is out of scope (TD-0138's unit owns it).

## Where the code differs from the spec

- A test project compiles no `.cs` file of another, and the projects bring different drivers and generate their own types (`NoteToAdd`, `CollectedAccount`), so what crosses projects is driver-free: numbers and SQL texts, in `TestHarness`.  Helpers that open a connection or build generated types stay in each project, shared within its folder.
- `BatchWriter.ChunkSize` is internal to `src/SqlSource`, which `Postgres`, `SqlServer` and `TestHarness` see; the floor and `SyncAsync` projects see it through `TestHarness`.
- Item 4's PostgreSQL `RealisticDatabase.ScalarAsync` copies `TestDatabases.ScalarAsync`: it calls it instead.

## Task 1: CA2100 (item 4)

1. Replace the `.editorconfig` section of `tests/DatabaseTests/TestHarness/EndToEndFiles.cs` with one `[tests/DatabaseTests/**.cs]` section that turns CA2100 off, its comment saying that every command there is a test's own SQL, never a user's.
2. Remove the 20 `SuppressMessage("...", "CA2100...")` attributes and any `using System.Diagnostics.CodeAnalysis;` left unused.
3. Make PostgreSQL's `Realistic/RealisticDatabase.ScalarAsync` call `TestDatabases.ScalarAsync` (or remove it for that call), and correct the comment of `TestDatabases.ExecuteAsync` if it still argues about CA2100.

## Task 2: the batch notes, PostgreSQL (items 1 and 12)

1. Add `tests/DatabaseTests/TestHarness/EndToEnd/NoteBatches.cs`, an internal static class of what every project's batch tests share: `ChunkSize => BatchWriter.ChunkSize`, `LaterFailureCount` derived from it (one and a half chunks), `FirstId = 101`, and the driver-free SQL texts the projects copy (PostgreSQL's temporary table, SQL Server's `CREATE TABLE` of a notes table by name, the count and max texts).
2. Add `tests/DatabaseTests/Postgres/EndToEnd/BatchNotes.cs`, the folder's static helper: `Notes(int)`, `DuplicateInTheSecondChunk()`, `RowsOf`, `OpenWithTemporaryNotesAsync`, `CountNotesAsync`, `MaxNoteIdAsync`, `CountAddedNotesAsync`.  `BatchQueryTests`, `SynchronousBatchTests` and `OpenConnectionTests` use it and lose their copies; their `ChunkSize` and `FirstId` come from `NoteBatches`.
3. `Postgres.Npgsql8/BatchQueryTests.cs`: the table text, `FirstId` and the count texts from `NoteBatches`, and its items array in one field as its SQL Server sibling holds it.
4. `Postgres.SyncAsync/Scenarios/BatchesScenarios.cs`: `ChunkSize`, `LaterFailureCount` and `FirstId` from `NoteBatches`.

## Task 3: the batch notes, SQL Server (items 1 and 12)

1. Add `tests/DatabaseTests/SqlServer/EndToEnd/BatchNotes.cs` with `DuplicateInTheSecondChunk`, `Items(int)`, `RowsOf`, the open and drop helpers, `CountNotesAsync` and `MaxNoteIdAsync`.  `BatchQueryTests`, `SynchronousBatchTests` and `OpenConnectionTests` use it, with `FirstId`, `"#notes"`, the table text and `ChunkSize` from it or `NoteBatches`.
2. `SqlServer.SqlClient61/BatchQueryTests.cs` and `SqlServer.SyncAsync/SqlServerDatabases.cs`: the table text and `FirstId` from `NoteBatches`; `SqlServer.SyncAsync/Scenarios/BatchesScenarios.cs`: `ChunkSize`, `LaterFailureCount` and `FirstId` from it, and `InsertFirst` writes `FirstId`, not `101`.

## Task 4: the `SyncAsync` calls and the pair (items 14 and 15)

1. Move the driver-free members of the two `Scenarios/Calls.cs` (`Open`, `Closed`, `InTransaction`, `TransactionNotPassed`, `CompletedTransaction`, `Writes(...)`, `Of`, `OfCollection`, `OpenAndClosed`) into one static class of `tests/DatabaseTests/TestHarness/SyncAsync/`; each project's `Calls` keeps its engine's table texts alone.
2. Give `Setup` the closed and in-transaction variants of a setup, and use them at the 31 sites that write them out; PostgreSQL's base write setups become `Writes(...)` and take SQL Server's name `WritesOpen`.
3. Put the match of a scenario's pair and the verdict switch in the harness, and make both `PairTests` and `ScenarioCoverage` use them.

## Task 5: the floor projects' copies and the seed's accounts (items 16 and 17)

1. Move the driver-free SQL that the floor projects copy (the xmin check, `SessionMark`'s texts, the `all_types` and streaming texts the spec names) into `TestHarness`, and use it from each copy.
2. Where a floor project must keep a copy of a test or helper that needs its driver or its generated types (`StreamingQueryTests`, `AllTypesQueryTests` with `SequenceOf`), list it as a copy in that folder's `AGENTS.md`.
3. SQL Server's `OpenConnectionTests` and `MethodCollectionTests` use `StreamingRows.Accounts`; PostgreSQL gets a holder of the seed's accounts in `EndToEnd/` that `StreamingQueryTests`, `OpenConnectionTests` and `CollectionQueryTests` use.

## Task 6: the record

Remove items 1, 4, 12, 14, 15, 16 and 17 from TD-0135's file without renumbering the rest, update its row in `docs/tech-debt/README.md`, and update any `AGENTS.md`, readme or architecture page that names a moved helper.

## Validation

`./format.sh`, then the tests of every changed project: `Postgres` and `SqlServer` by `./pre-commit-validation.sh`, and `Postgres.Npgsql8`, `SqlServer.SqlClient61`, `Postgres.SyncAsync` and `SqlServer.SyncAsync` by the commands of their readmes, since only separate or nightly jobs run them.
