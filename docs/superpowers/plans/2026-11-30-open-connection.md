# Generator Parameter `open-connection` Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `open-connection=off` makes a query's generated methods throw `InvalidOperationException` when a connection the user's code supplies is not open, in place of opening it.

**Architecture:** A new switch resolves through `QuerySettings` to `QueryMethod.OpensConnection`.  A computed `QueryMethod.RequiresOpenConnection` adds the kind of connection source.  `CommandWriter` and `BatchWriter` read it and write one inline check in place of the open, the `try` and the close.

**Tech Stack:** C# source generator (generated code C# 12, Roslyn 4.14.0 floor), xUnit v3 with Shouldly, Npgsql, Microsoft.Data.SqlClient, Docker for the database tests.

**Spec:** [docs/superpowers/specs/2026-11-30-open-connection-design.md](../specs/2026-11-30-open-connection-design.md)

## Global Constraints

- The parameter is `open-connection`, a switch with the values `on` and `off`, on by default.
- Under `on` the generated code does not change: no existing golden file and no existing expectation of a writer test is edited.
- Not open is `(State & ConnectionState.Open) == 0`.
- The message is `The connection given to the query '<QueryName>' is not open; its state is <State>.`, written as a concatenation with `SymbolDisplay.FormatLiteral`, as the other messages are.
- The exception is `global::System.InvalidOperationException`.  No new exception type, no new diagnostic, no `VersionPrefix` change (0.2.2 is above `v0.2.1`).
- The setting is a value on the plan, never an `ExecutionCapabilities` flag, and no helper takes a `bool` for it.
- `README.md` is the owner's: report what it would need, never edit it.
- Sidecars come only from `tools/describe-end-to-end.sh`, golden files only from `SQLSOURCE_UPDATE_GOLDEN=1`, the templater's corpus only from `SQLSOURCE_UPDATE_TEMPLATER_CORPUS=1`.  Run `./format.sh sql` before describing.
- Every commit passes `./pre-commit-validation.sh`, run in the background after the last edit, and ends with the line `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- Run every command in a login shell (`zsh -lc '…'`) from the worktree's root.

## Review Focus

1. A driver or wrapper that reports `Open | Fetching` is open, and `Connecting` and `Broken` are not (Task 5).
2. A project-wide `open-connection=off` with `open-connection=on` in one query: that query still opens its connection (Task 1).
3. A connection closed between a streaming method's call and its loop throws, and one opened between them works (Task 5).
4. A null argument, or a null borrowed source, gives its own message and no `NullReferenceException` from the check (Tasks 2 and 3).
5. A repository that is a struct, with a borrowed source and a stream, compiles under `off` (Task 3).

## Files

| File | Change |
|----|----|
| `src/SqlSource/Settings/GeneratorParameters.cs`, `GeneratorParameterList.cs`, `QuerySettings.cs` | The switch and `QuerySettings.OpensConnection` |
| `src/SqlSource/Generation/Methods/QueryMethod.cs`, `MethodPlanner.cs`, `MethodArguments.cs` | The plan's value, and the receiver's documentation |
| `src/SqlSource/Generation/Emitting/QueryMethods/CommandWriter.cs`, `HeaderWriter.cs` | The check, the bodies without a `try`, the `<exception>` line |
| `src/SqlSource/Generation/Emitting/QueryMethods/CollectionMethods/BatchWriter.cs` | The check of a collection method |
| `schemas/settings-v1.schema.json` | The name and the pattern |
| `tests/SqlSource.Tests/Generator/OpenConnectionParameterTests.cs` | Created: the setting reaches the method |
| `tests/SqlSource.Testing/Generator/Corpus/` | Scenarios under `off` |
| `tests/DatabaseTests/{Postgres,SqlServer}/EndToEnd/OpenConnectionTests.cs` | Created: the run-time behavior |
| `site/`, `docs/architecture/generator.md`, `examples/` | What the spec lists |

---

### Task 1: The setting

**Files:**
- Modify: `src/SqlSource/Settings/GeneratorParameters.cs`, `src/SqlSource/Settings/GeneratorParameterList.cs`, `src/SqlSource/Settings/QuerySettings.cs`, `src/SqlSource/Generation/Methods/QueryMethod.cs`, `src/SqlSource/Generation/Methods/MethodPlanner.cs:488-508`, `schemas/settings-v1.schema.json:48-62`
- Modify: `site/reference/generator-parameters.md`, `site/reference/settings.md:87`, `site/diagnostics.md:466` and `:1401`, `tests/SqlSource.Repository.Tests/Documentation/GeneratorParameterNames.cs`
- Test: create `tests/SqlSource.Tests/Generator/OpenConnectionParameterTests.cs`; modify `tests/SqlSource.Tests/Settings/QuerySettingsTests.cs`, `GeneratorParameterChoicesTests.cs`, `tests/SqlSource.Tests/Parsing/Markers/SqlGeneratorParameterScopeTests.cs`

**Interfaces:**
- Produces: `GeneratorParameters.OpenConnection = 2048`; `bool QuerySettings.OpensConnection { get; }`; `bool QueryMethod.OpensConnection { get; init; } = true`.  It is an init property, so no constructor call in the tests changes.

- [ ] **Step 1: Write the failing tests.**  `OpenConnectionParameterTests`, with the folder's first line and the shape of `ListPaddingParameterTests`:

```csharp
[Theory]
[InlineData(null, true)]
[InlineData("open-connection", true)]
[InlineData("open-connection=default", true)]
[InlineData("open-connection=off", false)]
[InlineData("OPEN-CONNECTION=OFF", false)]
public void Run_OpenConnection_ReachesTheMethodAsOpensConnection(string? parameter, bool expected)
// ... MethodRuns.SingleMethod(run).OpensConnection.ShouldBe(expected);

// The project turns it off and the query turns it on again.
[Fact]
public void Run_OpenConnectionOffInTheSettingsFile_IsOverriddenByTheQuery()
// settings file {"generatorParameters": ["open-connection=off"]}, query "-- generator: open-connection=on"
// ... MethodRuns.SingleMethod(run).OpensConnection.ShouldBeTrue();
```

  `QuerySettingsTests`: `Resolve_OpenConnectionOff_LeavesTheConnectionToTheCaller` asserts `OpensConnection.ShouldBeFalse()`, and `Resolve_NoLevelSaysAnything_GivesTheDefaults` gains the flag and `settings.OpensConnection.ShouldBeTrue()`.  `SqlGeneratorParameterScopeTests.Read_Words_NameTheirStates` gains `[InlineData("-- generator: open-connection=off", 2048, 0)]` and `[InlineData("-- generator: OPEN-CONNECTION", 2048, 2048)]`.

- [ ] **Step 2: Run them.**  `zsh -lc 'dotnet test --project tests/SqlSource.Tests -- --filter-class "SqlSource.Tests.Generator.OpenConnectionParameterTests"'`.  Expected: it does not compile, as `OpensConnection` is missing.

- [ ] **Step 3: Implement the setting.**  The flag goes after `MethodType`, in `All` and in `Defaults`, and its definition last in `Definitions`: `GeneratorParameterDefinition.Switch("open-connection", GeneratorParameters.OpenConnection, onByDefault: true)`.  `MethodPlanner` sets `OpensConnection = settings.OpensConnection` in the initializer beside `Host`.  Update the remarks of `GeneratorParameters` and the lists in the existing tests that name every default.

- [ ] **Step 4: Update the schema and the names.**  The schema's `enum` gains `"open-connection"` before `"default"`, and its pattern the alternative that `Schema_PatternOfGeneratorParameters_IsGeneratedFromTheParameters` expects, copied from that test's failure.  `GeneratorParameterNames.All` ends with `"open-connection"`.

- [ ] **Step 5: Write the parameter's section in the manual**, which the tests require: the row (`on`) in the table of defaults, the sentence of defaults, and the section `### open-connection` under `<a id="gp-open-connection"></a>` after `method-type`.  The section states, in the words of `site/AGENTS.md`: the values and the default; under `off` a method throws `InvalidOperationException` when the connection your code gives is not open, and never opens it; the three sources that count, and that a connection string or a data source changes nothing; that a stream throws when its loop starts; that a collection method checks an empty collection too, except with a marked method.  Add the name to the lists of `site/diagnostics.md` and to the defaults of `site/reference/settings.md`.

- [ ] **Step 6: Run the tests.**  `zsh -lc 'dotnet test --project tests/SqlSource.Tests && dotnet test --project tests/SqlSource.Tests.RoslynFloor && dotnet test --project tests/SqlSource.Repository.Tests'`.  Expected: PASS, with no golden file changed (`git status --short tests/SqlSource.Tests/Generator/Golden` is empty).

- [ ] **Step 7: Validate and commit**: `feat: add the generator parameter open-connection`.

### Task 2: Query methods that take a connection

**Files:**
- Modify: `src/SqlSource/Generation/Methods/QueryMethod.cs`, `src/SqlSource/Generation/Methods/MethodArguments.cs`, `src/SqlSource/Generation/Emitting/QueryMethods/CommandWriter.cs`, `src/SqlSource/Generation/Emitting/QueryMethods/HeaderWriter.cs`
- Test: `tests/SqlSource.Tests/Generation/Emitting/QueryMethods/QueryMethodWriterTests.cs`, `tests/SqlSource.Tests/Generation/Methods/MethodArgumentsTests.cs`

**Interfaces:**
- Consumes: `QueryMethod.OpensConnection`.
- Produces: `bool QueryMethod.RequiresOpenConnection`, computed, so it takes no part in equality: false when `OpensConnection`; otherwise true for `Source: null`, and by an exhaustive switch over `Source.Kind` true for `Factory` and `Borrowed`, false for `ConnectionString` and `DataSource`.  `internal static void CommandWriter.AppendConnectionCheck(in QueryMethodContext context, string indent)`, which Tasks 3 and 4 call.  `MethodArguments` gains a last optional parameter, `bool requiresOpenConnection = false`, which `Of` passes.

- [ ] **Step 1: Write the failing tests** in `QueryMethodWriterTests`, on `GetUser`, `Stream`, `SqlServerGetUser` and `SqlServerStream` `with { OpensConnection = false }`.  The check is one constant, at an indent:

```csharp
private static string ConnectionCheck(string indent) =>
    indent + "if ((connection.State & global::System.Data.ConnectionState.Open) == 0)\n"
    + indent + "{\n"
    + indent + "    throw new global::System.InvalidOperationException("
    + "\"The connection given to the query 'GetUser' is not open; its state is \" + connection.State + \".\");\n"
    + indent + "}\n";
```

  - `Append_OpenConnectionOff_IsTheWholeMethod`: the text of the whole method of `GetUser`.  `ArgumentNullException.ThrowIfNull(connection)` comes before the check, the check before the SQL, and the body has one level less indent than under `on`, with no `wasClosed`, no `OpenAsync`, no `CloseAsync`, no `try` and no `finally`.
  - `Append_OpenConnectionOff_Synchronous_ChecksWithoutOpening`: contains `ConnectionCheck("    ")`, and neither `.Open()` nor `.Close()`.
  - `Append_OpenConnectionOff_Streams_ChecksInsideTheIterator`: the index of `ConnectionCheck("        ")` is greater than the index of `static async `.
  - `Append_OpenConnectionOff_SqlServer_ChecksBeforeTheCompletedTransaction`: the index of `ConnectionCheck("    ")` is less than the index of `CompletedTransactionCheck("    ")`; the same inside the iterator for `SqlServerStream`.
  - `Append_OpenConnectionOff_DocumentsTheConnectionAndTheException`: contains `<param name="connection">The connection to run the query on.  It must be open.</param>` and `<exception cref="global::System.InvalidOperationException">The connection is not open.</exception>`, and for `Stream` `The connection to run the query on.  It must be open when the loop starts.`
  - `MethodArgumentsTests`: the receiver's documentation is each of the two texts above under `requiresOpenConnection: true`, and unchanged without it.

- [ ] **Step 2: Run them.**  `zsh -lc 'dotnet test --project tests/SqlSource.Tests -- --filter-class "SqlSource.Tests.Generation.Emitting.QueryMethods.QueryMethodWriterTests"'`.  Expected: the new tests FAIL, as the code still opens the connection.

- [ ] **Step 3: Implement.**  In `CommandWriter.AppendBody`, when `context.Method.RequiresOpenConnection`: `AppendConnectionCheck`, which ends in a blank line, the completed-transaction check, `AppendSql`, then the command, the bindings and the execution at `indent`.  `AppendOpen` and `AppendClose` are not called.  `HeaderWriter.AppendDocumentation` writes the `<exception>` line before `ListWriter.AppendDocumentation`.  `MethodArguments` gains two static receivers beside `Receiver` and `StreamReceiver`.  Update the summary of `QueryMethodWriter`, which says that a method opens the connection.

- [ ] **Step 4: Run the tests of `tests/SqlSource.Tests` and `tests/SqlSource.Tests.RoslynFloor`.**  Expected: PASS, with no golden file changed.

- [ ] **Step 5: Validate and commit**: `feat: check the connection of a query method under open-connection=off`.

### Task 3: Repository methods

**Files:**
- Modify: `src/SqlSource/Generation/Emitting/QueryMethods/CommandWriter.cs`
- Test: `tests/SqlSource.Tests/Generation/Emitting/QueryMethods/RepositoryMethodWriterTests.cs`, `tests/SqlSource.Tests/Generator/OpenConnectionParameterTests.cs`

**Interfaces:**
- Consumes: `QueryMethod.RequiresOpenConnection`, `CommandWriter.AppendConnectionCheck`.
- Produces: `internal static void CommandWriter.AppendAcquire(in QueryMethodContext context, ConnectionSource source, string indent)`, made internal for Task 4.

- [ ] **Step 1: Write the failing tests** in `RepositoryMethodWriterTests`, on `Repository with { OpensConnection = false, Source = … }`:
  - `Append_OpenConnectionOff_Borrowed_ChecksAfterTheSource`: `var connection = this._dataSource ?? {NullSource};` is followed by the check on the next line, and the text has no `wasClosed`.  The null source's throw comes first, so the check never reads a null.
  - `Append_OpenConnectionOff_Factory_ChecksInsideTheDisposalScope`: the acquire, `ConnectionScope`, then the check, for a synchronous factory and for one that is awaited.
  - `Append_OpenConnectionOff_AConnectionOfItsOwn_IsTheMethodUnderOn`: for `ConnectionString` and `DataSource`, the whole text equals that of the same method with `OpensConnection = true`.
  - `Append_OpenConnectionOff_LocalNamedConnection1_IsTheOneChecked`: with a token or source named `connection`, as the existing test at line 497 sets it up, the check reads `connection1.State` in both places.
  - `OpenConnectionParameterTests.Run_OpenConnectionOffInAStructRepositoryThatStreams_Compiles`: a struct repository with a marked `DbConnection` property and a query of `IAsyncEnumerable`; the run is clean and `GeneratedCodeWarnings` is empty.

- [ ] **Step 2: Run them.**  `zsh -lc 'dotnet test --project tests/SqlSource.Tests -- --filter-class "SqlSource.Tests.Generation.Emitting.QueryMethods.RepositoryMethodWriterTests"'`.  Expected: the first, second and fourth FAIL.

- [ ] **Step 3: Implement.**  A repository's method that requires an open connection writes `AppendSql`, `AppendAcquire`, `AppendConnectionCheck`, then the command at `indent`.

- [ ] **Step 4: Run the tests of `tests/SqlSource.Tests` and `tests/SqlSource.Tests.RoslynFloor`.**  Expected: PASS, with no golden file changed.

- [ ] **Step 5: Validate and commit**: `feat: check the connection of a repository method under open-connection=off`.

### Task 4: Collection methods and the corpus

**Files:**
- Modify: `src/SqlSource/Generation/Emitting/QueryMethods/CollectionMethods/BatchWriter.cs`, `src/SqlSource/Generation/Emitting/QueryMethods/CommandWriter.cs`
- Modify: `tests/SqlSource.Testing/Generator/Corpus/QueryMethodCorpus.cs`, `CorpusRepositoryScenarios.cs`
- Test: `tests/SqlSource.Tests/Generation/Emitting/QueryMethods/BatchMethodWriterTests.cs`, `tests/SqlSource.Tests/Generator/Golden/`

**Interfaces:**
- Consumes: `AppendConnectionCheck`, `AppendAcquire`, `RequiresOpenConnection`.

- [ ] **Step 1: Write the failing tests** in `BatchMethodWriterTests`, on `Batch with { OpensConnection = false }`:
  - `Append_OpenConnectionOff_ChecksBeforeTheEmptyReturn`: the index of the check is less than that of `parameters.GetEnumerator()`, and on SQL Server less than that of the completed-transaction check.
  - `Append_OpenConnectionOff_Borrowed_ChecksBeforeTheEmptyReturn`: acquire, check, enumerator, in this order.
  - `Append_OpenConnectionOff_Factory_ChecksAfterTheEmptyReturn`: enumerator, empty return, acquire with its scope, check, in this order.
  - `Append_OpenConnectionOff_NeverOpensOrCloses`: no `OpenAsync`, `CloseAsync` or `wasClosed`, asynchronous and synchronous, for transaction modes `On` and `Off`.
  - `Append_OpenConnectionOff_SqlServerOwnTransaction_StillRestoresTheSessionsLevel`: the `finally` holds the restore and no close; with `TransactionMode.Off` there is no outer `finally`.

- [ ] **Step 2: Run them.**  `zsh -lc 'dotnet test --project tests/SqlSource.Tests -- --filter-class "SqlSource.Tests.Generation.Emitting.QueryMethods.BatchMethodWriterTests"'`.  Expected: FAIL.

- [ ] **Step 3: Implement.**  The outer `try` and `finally` are written when the method opens its connection or has `RestoresSessionIsolation`, and the close only when it opens it.  `BatchWriter` takes `tryIndent` and `loopIndent` from that.  The order under `off` is the one the tests state.

- [ ] **Step 4: Add the corpus scenarios** at the end of `Shared`, with the settings `{"generatorParameters": ["open-connection=off"]}`: `shapes-caller-opens`, `collections-caller-opens`, `repository-factory-caller-opens`, `repository-borrowed-caller-opens` and `collection-method-caller-opens`, the last with `method-type=both` and a stream.  `RepositoryOfFactory` gains a `settings` parameter.

- [ ] **Step 5: Write the golden files and read them.**  Run `zsh -lc 'SQLSOURCE_UPDATE_GOLDEN=1 dotnet test --project tests/SqlSource.Tests -- --filter-class "SqlSource.Tests.Generator.QueryMethodCorpusTests"'`, then again without the variable.  Expected: ten new files, none changed, and `(none)` for the diagnostics, the errors and the warnings of each.

- [ ] **Step 6: Run the tests of `tests/SqlSource.Tests` and `tests/SqlSource.Tests.RoslynFloor`.**  Expected: PASS.

- [ ] **Step 7: Validate and commit**: `feat: check the connection of a collection method under open-connection=off`.

### Task 5: PostgreSQL end to end

**Files:**
- Modify: `tests/DatabaseTests/Postgres/EndToEnd/Queries/{Methods,Streaming,Batches,Repository}.sql` and their sidecars, `RepositoryQueries.cs`, `VariantCopyTests.cs`, `tests/DatabaseTests/Postgres/README.md`, the templater's corpus
- Modify: `tests/DatabaseTests/Postgres.SyncAsync/RepositoryQueries.cs`, `Scenarios/{Methods,Batches,Repository}Scenarios.cs`
- Create: `tests/DatabaseTests/Postgres/EndToEnd/OpenConnectionTests.cs`, `tests/DatabaseTests/Postgres/EndToEnd/StatedConnection.cs`

**Interfaces:**
- Produces: the copies `TouchAccountCallerOpens`, `TouchAccountCallerOpensSync`, `StreamAccountsCallerOpens`, `InsertNoteCallerOpens`, `InsertNoteCallerOpensSync`, `InsertNoteInRepositoryCallerOpens`, `GetNoteCallerOpens`, `GetNoteCallerOpensSync`, `ListNotesCallerOpens`, each its original under `open-connection=off` (and `method-type=sync` for `Sync`), with the original's model markers.  `ClosedFactoryRepository(NpgsqlDataSource dataSource)`, whose marked pair returns `dataSource.CreateConnection()` unopened and keeps each in `Connections`.  `StatedConnection(DbConnection inner) : DbConnection`, which delegates to `inner` and has `ConnectionState ReportedState { get; set; }` as its `State`.  Task 6 uses the same names but `StatedConnection`.

- [ ] **Step 1: Add the copies and the repository**, then run `zsh -lc './format.sh sql && tools/describe-end-to-end.sh'`, and the templater's corpus with `SQLSOURCE_UPDATE_TEMPLATER_CORPUS=1` on `SqlSource.Tests.Parsing.Templating.TemplatingCorpusTests`.  Add a row to `VariantCopyTests` for each copy.

- [ ] **Step 2: Write `OpenConnectionTests`.**  A closed connection's throw is `Should.ThrowAsync<InvalidOperationException>` (or `Should.Throw`) with the message `The connection given to the query '<name>' is not open; its state is Closed.`, and the connection is `Closed` after it.
  - `TouchAccountCallerOpens_ClosedConnection_ThrowsAndStaysClosed`, and its `Sync`.
  - `TouchAccountCallerOpens_OpenConnection_RunsAndLeavesItOpen`, and its `Sync`.
  - `TouchAccountCallerOpens_ReportedState_IsReadByItsOpenFlag`: a theory on `StatedConnection` over an open connection: `Open | Fetching` and `Open | Executing` run; `Connecting` and `Broken` throw with that state in the message.
  - `StreamAccountsCallerOpens_ClosedConnection_ThrowsWhenTheLoopStarts`: the call itself does not throw, and the first `MoveNextAsync` does.
  - `StreamAccountsCallerOpens_OpenedAfterTheCall_ReadsTheRows` and `_ClosedAfterTheCall_Throws`.
  - `InsertNoteCallerOpens_ClosedConnection_Throws`: a theory over no items and one item, and its `Sync`.
  - `InsertNoteCallerOpens_OpenConnection_AddsTheNotes`, into a temporary table of its own connection as `BatchQueryTests` does.
  - `InsertNoteInRepositoryCallerOpens_ClosedConnection_Throws`: no items and one item.
  - `GetNoteCallerOpens_BorrowedClosed_Throws`, `_BorrowedOpen_ReadsTheRow`, `_DataSource_ReadsTheRow`, `_ConnectionString_ReadsTheRow`, and `GetNoteCallerOpensSync_BorrowedClosed_Throws`.
  - `GetNoteCallerOpens_FactoryClosed_ThrowsAndDisposesTheConnection`, where the disposal shows as the `ObjectDisposedException` of an `OpenAsync` after it, and its `Sync`; `GetNoteCallerOpens_FactoryOpen_ReadsTheRow`, through the `FactoryRepository` that exists.
  - `ListNotesCallerOpens_BorrowedClosed_ThrowsWhenTheLoopStarts`.

- [ ] **Step 3: Run them.**  `zsh -lc 'dotnet test --project tests/DatabaseTests/Postgres -- --filter-class "SqlSource.DatabaseTests.Postgres.EndToEnd.OpenConnectionTests"'`, then with `VariantCopyTests`.  Expected: PASS.  Prove that the tests can fail: make `RequiresOpenConnection` return false, run them, see the closed-connection tests FAIL, and restore it.

- [ ] **Step 4: Cover the new pairs in `tests/DatabaseTests/Postgres.SyncAsync`**, which mirrors the queries under `method-type=both`, and which the nightly alone runs.  Mirror `ClosedFactoryRepository` in its `RepositoryQueries.cs`.  Give `TouchAccountCallerOpens`, `InsertNoteCallerOpens`, `InsertNoteInRepositoryCallerOpens` and `GetNoteCallerOpens`, the last on each repository, an `open` and a `closed` scenario, and the two collection methods `Empty`, `ChunkBoundary` and `LaterChunkFailure`.  The `Sync` copies and the streams have no pair.  Run `zsh -lc 'dotnet test --project tests/DatabaseTests/Postgres.SyncAsync -p:RunSyncAsync=true'`.  Expected: PASS, with no new known difference.

- [ ] **Step 5: Run the rest** of `tests/DatabaseTests/Postgres` and of `tests/DatabaseTests/Postgres.Npgsql8`, which links three of the changed `.sql` files, and update the README's rows of the four files.  Expected: PASS.

- [ ] **Step 6: Validate and commit**: `test: run open-connection=off on PostgreSQL`.

### Task 6: SQL Server end to end

**Files:** as Task 5, under `tests/DatabaseTests/SqlServer/EndToEnd/`, without `StatedConnection`.  `ClosedFactoryRepository(string appConnectionString)` returns `new SqlConnection(appConnectionString)` unopened.

**Interfaces:**
- Consumes: the names of Task 5.

- [ ] **Step 1: Add the copies and the repository**, describe, write the templater's corpus and the rows of `VariantCopyTests`, as in Task 5.

- [ ] **Step 2: Write `OpenConnectionTests`** with the tests of Task 5 that do not use `StatedConnection` or a data source, and these two:
  - `TouchAccountCallerOpens_ClosedWithItsTransaction_SaysTheConnectionIsNotOpen`: begin a transaction, close the connection, pass the transaction; the message is that of the connection, and does not contain "has completed".
  - `InsertNoteCallerOpens_OpenConnection_RestoresTheSessionsIsolationLevel`: set the session to `SERIALIZABLE`, run two items with no transaction given, and read the session's level as `BatchQueryTests` does; it is still `SERIALIZABLE`, and the connection is open.

- [ ] **Step 3: Run them.**  `zsh -lc 'dotnet test --project tests/DatabaseTests/SqlServer -- --filter-class "SqlSource.DatabaseTests.SqlServer.EndToEnd.OpenConnectionTests"'`.  Expected: PASS.  Prove that they can fail, as in Task 5.

- [ ] **Step 4: Cover the new pairs in `tests/DatabaseTests/SqlServer.SyncAsync`**, as in Task 5 with its own command, `zsh -lc 'dotnet test --project tests/DatabaseTests/SqlServer.SyncAsync -p:RunSyncAsync=true'`.  Expected: PASS.

- [ ] **Step 5: Run the rest** of `tests/DatabaseTests/SqlServer` and of `tests/DatabaseTests/SqlServer.SqlClient61`.  Expected: PASS.

- [ ] **Step 6: Validate and commit**: `test: run open-connection=off on SQL Server`.

### Task 7: The manual, the architecture and the examples

**Files:**
- Modify: `site/reference/connection-methods.md`, `collection-methods.md`, `synchronous-methods.md`, `repositories.md`, `repository-connections.md`, `site/start/transactions.md`, `docs/architecture/generator.md`
- Modify: `examples/{PostgresExamples,SqlServerExamples}/Methods/OrderQueries.sql`, `OrderQueries.cs`, `README.md`
- Create: `examples/{PostgresExamples,SqlServerExamples}/Repository/ShipmentRepository.sql`, `ShipmentRepository.cs`, and their sidecars

- [ ] **Step 1: Update the manual.**  The rule's one home is `#gp-open-connection` of Task 1.  Each other page says in a sentence or two what changes under `off` and links there: the connection (`connection-methods.md#method-connection`), the collection method's connection, the synchronous method's, what a repository method does with a marked method's and a borrowed connection, and the sentence of `start/transactions.md` that says that a method opens a closed connection.  Run the grep of `site/AGENTS.md` over the changed pages.

- [ ] **Step 2: Update `docs/architecture/generator.md`**: the resolved settings that reach a method (line 481), step 4 of a query method, the stream, and steps 1 and 4 of a collection method.

- [ ] **Step 3: Add the examples.**  `Methods/OrderQueries.sql`: `ShipOrder -> rowcount` under `-- generator: open-connection=off`, which sets `shipped_at` on PostgreSQL and `shipped_on` on SQL Server where it is null, and a method of `OrderQueries` that takes an open connection and a transaction and calls it.  `Repository/ShipmentRepository`: one query, `ListUnshippedOrders`, whose file header sets `open-connection=off`, on a primary-constructor `DbConnection` that a property marks `[SqlSourceConnection]`.  The READMEs get a row or a sentence for each.  Format, describe and write the templater's corpus, as in Task 5.

- [ ] **Step 4: Verify.**  `zsh -lc 'dotnet build SqlSource.slnx && dotnet test --project tests/SqlSource.Repository.Tests && tools/build-site.sh'`.  Expected: no warning, PASS.

- [ ] **Step 5: Read `README.md` and `src/SqlSource.Tool/README.md`** for a statement that `off` makes wrong.  Report what is found in the first to the owner; fix the second.

- [ ] **Step 6: Validate and commit**: `docs: document and show open-connection`.

### Task 8: The whole branch

- [ ] **Step 1:** `./pre-commit-validation.sh --full` in the background.  Expected: exit code 0.
- [ ] **Step 2:** Run `branch-review:review`, fix its findings and run it again until it comes back clean.
- [ ] **Step 3:** Report the result, with what `README.md` would need.  Offer the pull request; its description says that ten golden files are new and none changed.
