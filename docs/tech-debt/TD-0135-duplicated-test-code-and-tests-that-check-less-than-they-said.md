# TD-0135 - Duplicated test code, and tests that check less than their comment said

## Problem

The maintainability review of 2026-12-02 read every test project for duplicated arrangement and helpers, uneven conventions and over-long classes, and read every test's comments against its assertions.  A checker confirmed each location below.  Paths are under `tests/`.

### Duplication and conventions

- **1.** **The batch tests' notes helpers are copied in each engine's end-to-end folder and beyond.**  `BatchQueryTests`, `SynchronousBatchTests` and `OpenConnectionTests` each declare `FirstId`, the `notes` table, the item builders and the count queries.
  - PostgreSQL, `DatabaseTests/Postgres/EndToEnd/`: `FirstId` (3) `BatchQueryTests.cs:36`, `SynchronousBatchTests.cs:33`, `OpenConnectionTests.cs:19`; the temporary table (3) `BatchQueryTests.cs:703`, `SynchronousBatchTests.cs:36`, `OpenConnectionTests.cs:21`; `DuplicateInTheSecondChunk`, `Notes(int)` and `RowsOf` (2 each) at `BatchQueryTests.cs:673`, `:688`, `:691` and `SynchronousBatchTests.cs:682`, `:697`, `:700`; `CountNotes` (4) `BatchQueryTests.cs:710`, `SynchronousBatchTests.cs:726`, `OpenConnectionTests.cs:437`, `:443`; `MaxNoteId` (2) `BatchQueryTests.cs:716`, `SynchronousBatchTests.cs:732`; `CountAddedNotes` (2) `BatchQueryTests.cs:723`, `SynchronousBatchTests.cs:739`.
  - SQL Server, `DatabaseTests/SqlServer/EndToEnd/`: `FirstId` (3) `BatchQueryTests.cs:39`, `SynchronousBatchTests.cs:39`, `OpenConnectionTests.cs:20`; `"#notes"` (3) at `:42`, `:42`, `:23`; the `CREATE TABLE` text (3) `BatchQueryTests.cs:1296-1299`, `SynchronousBatchTests.cs:1129-1132`, `OpenConnectionTests.cs:26-29`; `DuplicateInTheSecondChunk` (2) `BatchQueryTests.cs:1255`, `SynchronousBatchTests.cs:1104`; `Items(int)` (3) `BatchQueryTests.cs:1271`, `SynchronousBatchTests.cs:1120`, `OpenConnectionTests.cs:422`; `RowsOf` (2) `BatchQueryTests.cs:1274`, `SynchronousBatchTests.cs:1123`; the open and drop helpers (4) `BatchQueryTests.cs:1288`, `:1312`, `SynchronousBatchTests.cs:1143`, `:1157`; `CountNotes` (4) `BatchQueryTests.cs:1318`, `SynchronousBatchTests.cs:1163`, `OpenConnectionTests.cs:440`, `:446`; `MaxNoteId` (2) `BatchQueryTests.cs:1332`, `SynchronousBatchTests.cs:1169`.
  - Other projects: the PostgreSQL table text at `DatabaseTests/Postgres.Npgsql8/BatchQueryTests.cs:112`, `:129`; the SQL Server table text at `DatabaseTests/SqlServer.SqlClient61/BatchQueryTests.cs:22-26` and `DatabaseTests/SqlServer.SyncAsync/SqlServerDatabases.cs:61-63`; `FirstId` at `DatabaseTests/Postgres.SyncAsync/Scenarios/BatchesScenarios.cs:25` and `DatabaseTests/SqlServer.SyncAsync/Scenarios/BatchesScenarios.cs:29`, whose `InsertFirst` (`:41-44`) writes `101` beside a comment that names `FirstId`; a literal `101` at `Postgres.Npgsql8/BatchQueryTests.cs:26`, `:44`, `:62`, `:79`, `:94` and `SqlServer.SqlClient61/BatchQueryTests.cs:34`, `:36`; the open and count helpers at `Postgres.Npgsql8/BatchQueryTests.cs:105`, `:119`, `:125`, `:136` and `SqlServer.SqlClient61/BatchQueryTests.cs:114`, `:123`, `:129`, `:138`.
  - `Postgres.Npgsql8/BatchQueryTests.cs` writes the same items array in five tests (`:26`, `:44`, `:62`, `:79`, `:94`), where its SQL Server sibling holds it in one field.
- **4.** **CA2100 is suppressed by attribute 20 times in 15 files of `DatabaseTests/`**, while `.editorconfig` turns it off for one file: `TestHarness/EndToEnd/WrappingConnection.cs:116`, `TestHarness/SyncAsync/PairRunner.cs:249`, `Postgres/Describer/Walk/SetOperationTests.cs:40`, `Postgres/Describer/Walk/PlanOutputTests.cs:53`, `Postgres/Realistic/RealisticDatabase.cs:14`, `Postgres/Realistic/Describer/RealisticNullabilityOracle.cs:26`, `Postgres/Realistic/Generation/RealisticParameters.cs:42`, `Postgres/Renaming/PostgresCatalogWords.cs:49`, `Postgres/EndToEnd/RunTimeTests.cs:288`, `SqlServer/Describer/ProofTests.cs:1579`, `SqlServer/Realistic/RealisticDatabase.cs:14`, `SqlServer/Realistic/Describer/RealisticNullabilityOracle.cs:27`, `SqlServer/Realistic/Generation/RealisticParameters.cs:46`, `SqlServer/EndToEnd/BatchQueryTests.cs:1222`, `:1285`, `:1309` and `SqlServer/EndToEnd/SynchronousBatchTests.cs:930`, `:1066`, `:1140`, `:1154`.  The PostgreSQL `RealisticDatabase.ScalarAsync` suppresses it over a call that `TestHarness/TestDatabases.cs:33` says CA2100 does not report, and copies `TestDatabases.ScalarAsync`.
- **12.** **The generator's chunk size, `1000`, is copied 6 times**, so a change to it leaves the chunk-boundary tests passing without crossing a chunk: `DatabaseTests/Postgres.SyncAsync/Scenarios/BatchesScenarios.cs:19`, `DatabaseTests/SqlServer.SyncAsync/Scenarios/BatchesScenarios.cs:23`, `DatabaseTests/Postgres/EndToEnd/BatchQueryTests.cs:33`, `DatabaseTests/Postgres/EndToEnd/SynchronousBatchTests.cs:30`, `DatabaseTests/SqlServer/EndToEnd/BatchQueryTests.cs:36` and `DatabaseTests/SqlServer/EndToEnd/SynchronousBatchTests.cs:36`.  `LaterFailureCount = 1500` is derived by hand twice, at `:22` and `:26` of the two `BatchesScenarios.cs`.
- **14.** **The two `SyncAsync` projects copy their driver-free `Calls`** (`Postgres.SyncAsync/Scenarios/Calls.cs:11-15`, `:20-62` against `SqlServer.SyncAsync/Scenarios/Calls.cs:11-15`, `:31-73`), and spell the same setups differently: SQL Server has a `Writes(...)` helper that PostgreSQL writes by hand at `AllTypesScenarios.cs:22`, `JsonScenarios.cs:76`, `MethodsScenarios.cs:12` and `BatchesScenarios.cs:36`; the base setup is `Writes` in PostgreSQL and `WritesOpen` in five SQL Server files; and the closed and in-transaction variants are written out 31 times, 14 in PostgreSQL and 17 in SQL Server.
- **15.** **"The pair of a scenario" is defined 3 times**: `DatabaseTests/Postgres.SyncAsync/PairTests.cs:26`, `DatabaseTests/SqlServer.SyncAsync/PairTests.cs:26` and `DatabaseTests/TestHarness/SyncAsync/ScenarioCoverage.cs:55`, and the verdict switch is identical at `:30-41` of both `PairTests.cs`.
- **16.** **The floor projects copy end-to-end tests and driver-free SQL that no AGENTS.md lists as copies**: `DatabaseTests/Postgres.Npgsql8/StreamingQueryTests.cs:41` copies `Postgres/EndToEnd/StreamingQueryTests.cs:257`; `Postgres.Npgsql8/AllTypesQueryTests.cs:159`, `:183`, `:213` copy `Postgres/EndToEnd/AllTypesQueryTests.cs:267`, `:291`, `:307`, with `SequenceOf` (`:144` against `:254`); the xmin check is written at `Postgres.Npgsql8/SynchronousQueryTests.cs:98`, `Postgres/EndToEnd/SynchronousMethodTests.cs:369` and `Postgres/EndToEnd/MethodQueryTests.cs:326`; and `SqlServer.SqlClient61/StreamingQueryTests.cs:44`, `:64` copy the texts of `SqlServer/EndToEnd/SessionMark.cs:13`, `:15`.
- **17.** **The seed's three accounts are written out again** at `DatabaseTests/SqlServer/EndToEnd/OpenConnectionTests.cs:33` and `MethodCollectionTests.cs:18`, beside `StreamingRows.Accounts`, and at `DatabaseTests/Postgres/EndToEnd/StreamingQueryTests.cs:26`, `OpenConnectionTests.cs:25` and `CollectionQueryTests.cs:17`, which have no shared holder.

### Tests that check less than their comment said

The review corrected each comment to say what the assertions check.  These 45 gaps remain.  "Elsewhere" marks a claim that another test checks, so that only the comment was wrong.

- `DatabaseTests/Postgres/Describer/Walk/WalkTests.cs:219`, `DescribeAsync_GatedQuery_LeavesNoStatementAndThePlanCacheModeAsOpenReadIt`: of the settings `open` reads, only `plan_cache_mode` is read back; `search_path` and `standard_conforming_strings` are not.
- `DatabaseTests/SqlServer/Describer/ProofTests.cs:1170`, `Set_AnsiWarningsOff_OverflowIsNull`: no run sets `ARITHABORT ON`, so `ANSI_WARNINGS ON` with it is not checked.
- `DatabaseTests/SqlServer/EndToEnd/StreamingQueryTests.cs:182`, `StreamAccounts_DisposedBeforeTheFirstRow_OpensNothing`; `DatabaseTests/SqlServer/EndToEnd/BatchQueryTests.cs:93`, `InsertNote_Empty_ReturnsEmptyAndLeavesTheConnectionClosed`; and `DatabaseTests/SqlServer/EndToEnd/SynchronousBatchTests.cs:123`, `InsertNoteSync_Empty_ReturnsEmptyAndLeavesTheConnectionClosed`: each checks that the connection is closed after, which an open and a close would also give; none records that nothing opened it.
- `DatabaseTests/SqlServer/EndToEnd/OpenConnectionTests.cs:401`, `InsertNoteCallerOpens_OpenConnection_RestoresTheSessionsIsolationLevel`: the level before and after is the same, so a transaction that never changed it passes too.
- `SqlSource.Repository.Tests/Documentation/InboundSiteReferenceTests.cs:106`, `References_OfTheRepository_AreFound`: requires a reference of two forms only, not one of every form `References` reads.
- `SqlSource.Tests/GeneratorFolderTests.cs:10`, `GeneratorFolder_Files_AreAllTestClasses`: checks file names end in `Tests.cs`, not that each file is a test class; the name still claims more.
- `SqlSource.Tests/Generation/Converters/ConverterReaderTests.cs:14`, `Run_ConvertersInAnExtensionBlock_ReportsSqlsrc277AtEachMethod`: nothing asserts that `GetId` gets no method.
- `SqlSource.Tests/Generation/Methods/MethodArgumentsTests.cs:83`, `Of_BatchMethod_TakesTheItemsAsParameters`: never checks that no new name is reserved.
- `SqlSource.Tests/Generation/Placement/TypePlacementTests.cs:520`, `Of_NestedClassMadePublicByAnotherQuery_IsUsable`: checks a class made protected; the name still says public.
- `SqlSource.Tests/Generation/Repositories/HeldFactoryReaderTests.cs:1020`, `Read_Holder_SaysWhetherItCanBeNull`: no class holder among the rows (elsewhere, `Read_ExplicitImplementation_IsCastFromEachHolderOfItsClass`).
- `SqlSource.Tests/Generation/Repositories/HeldFactoryReaderTests.cs:1985`, `Read_ImplementationThatANewMemberHides_IsReachedThroughTheInterface`: `Location` is never checked (the property and default cases are elsewhere).
- `SqlSource.Tests/Generation/Types/MappedTypes/TransitivePackageAssembliesTests.cs:42`, `Of_EscapedEntry_IsDecoded`: `%23` alone is decoded only elsewhere, in `Of_Entries_AreDecodedSortedAndDistinct`.
- `SqlSource.Tests/Generator/CachingTypeTests.cs:322`, `Run_ColumnTypesOfAFolderFileEdited_RetypesOnlyThatFoldersFile`: nothing reads the mapped types.
- `SqlSource.Tests/Generator/CollectionMethodTests.cs:321`, `Run_QueryWithAList_CompilesTheCollectionMethod`: the list's count, check and SQL per item are not checked.
- `SqlSource.Tests/Generator/ConverterCompileTests.cs:16`: no query of the shape `none` is compiled.
- `SqlSource.Tests/Generator/GeneratorParameterLevelTests.cs:91`, `Run_ReservedTokenInAKeptComment_IsReportedAndTheFileGivesNoMembers`: no row for `SettingLevel.Query`.
- `SqlSource.Tests/Generator/RepositoryDiagnosticsTests.cs:352`, `Run_DefaultVisibilityReachableAsProtectedWithModels_ReportsSqlsrc123`: nothing checks that the models are still generated.
- `SqlSource.Tests/Parsing/SqlFileParserParameterTests.cs:1123`, `Parse_SqlServerNegatedListInAWindowedAggregate_HasNone`: elsewhere, `Parse_SqlServerListThatTakesAnEmptyForm_HasNone`.
- `SqlSource.Tests/Parsing/SqlDialectRulesTests.cs:201`, `IsSpace_ZeroWidthSpace_IsASpaceUnderSqlServerAlone`: elsewhere, `IsParameterNameCharacter_OfEachDialect_ReadsTheServersRuleUnderSqlServerAlone`.
- `SqlSource.Tests/Parsing/Tokens/SqlListSegmentsTests.cs:209`, `Split_QueryWithoutAList_IsOneLiteral`: compares by value; identity is checked elsewhere, in `Split_NoList_ReturnsTheSameInstance`.
- `SqlSource.Tests/SettingsFiles/SettingsFileReaderTests.cs:662`, `Read_LibraryTypesWithAMovedMember_LeavesTheLevelEqual`: the two levels differ, and only `LibraryTypes` is compared; the name still says the level is equal.
- `SqlSource.Tests/Settings/TypeOverrides/TypeKeyTextTests.cs:135`, `WritePart_TextWithANul_IsReadBackAsItsText`: that the written part holds the NUL is checked elsewhere, by a row of `WritePart_Text_IsQuotedWhenItNeedsIt`.
- `SqlSource.Tests/TestHarness/SyncAsync/PairRunnerTests.cs:13`, `RunAsync_PrepareAndTables_RunOnTheConnectionOfEachCall`: never reads which connection a command ran on; no test checks Prepare's.
- `SqlSource.Tool.Testing/OnlineBuilds.cs:69`, run by `Build_OnlineWithAQueryTheServerRefuses_FailsAtTheQuery` of both engines: nothing checks that the generator's no-entry error is present.
- `SqlSource.Tool.Tests/TestClockTests.cs:79`, `Advance_PastADelay_EndsIt`: never checks that the wait does not end by itself, and moves the clock to the delay, not past it.
- `SqlSource.Tool.Tests/Commands/SecretTests.cs:456`, `Run_PasswordWherePathsStand_IsNeverPrinted`: reads no log.
- `SqlSource.Tool.Tests/Commands/SecretTests.cs:436`, `Run_ConnectionStringWherePathsStand_IsNeverPrinted`: never checks the mark or the position in the log.
- `SqlSource.Tool.Tests/Describing/ConnectionTests.cs:391`, `For_TwoNamesWithOneVariableAndOneOnTheCommandLine_NeitherHasAConnection`: only `app-v2`'s value is asserted null.
- `SqlSource.Tool.Tests/Describing/FileOutcomesTests.cs:103`, `Decide_NothingDescribedAndSameQueries_IsUnchangedThoughTheTextWouldDiffer`: the old file has the revision key; its absence is elsewhere, in `Decide_AllEntriesKeptWithoutRevisionKey_IsUnchanged`.
- `SqlSource.Tool.Tests/Describing/Postgres/PostgresSessionColumnTests.cs:321`, `DescribeAsync_TypeOfAColumnThatTypesLacks_IsSqlsrc225AtResolveTypeAndAsksNoCheck`: no test lacks several types, so the order of `CheckTypes` is not checked.
- `SqlSource.Tool.Tests/Describing/Postgres/PostgresSessionRelationTests.cs:91`, `DescribeAsync_PartitionsThatFails_ReadsTheAppendAsASetOperation`, and `SqlSource.Tool.Tests/Describing/Postgres/PostgresSessionPlanTests.cs:231`, row `no-plan-and-an-error`: no log is read (elsewhere, in `PostgresEventsRelationTests` and `PostgresEventsPlanTests`).
- `SqlSource.Tool.Tests/Describing/Postgres/Walk/NullabilityWalkGroupingSetsTests.cs:137`, `Run_GroupingSetsBesideAnUnknownJoin_KeepsNoOrigin`: the walk always meets the grouping sets first, and `Reason` is never asserted.
- `SqlSource.Tool.Tests/Describing/Postgres/Walk/NullabilityWalkSubPlanTests.cs:196`, `Run_InitPlanOfATypeInNoFamily_KeepsNoOrigin`: no row of an array type.
- `SqlSource.Tool.Tests/Describing/Postgres/Walk/NullabilityWalkValuesTests.cs:61`: no test builds a Values Scan under a join.
- `SqlSource.Tool.Tests/Describing/SqlServer/SqlServerErrorsTests.cs:72`, `Parameters_MessageNamesNoParameterOfTheList_NamesTheFirstUndeclared`: the result is the same whether a name is read whole or by substring.
- `SqlSource.Tool.Tests/Describing/SqlServer/SqlServerSessionProofTests.cs:263`, `DescribeAsync_OriginsFails_NullableAndGoesOn`: no session-level case of rows that are not the columns (elsewhere, at unit level).
- `SqlSource.Tool.Tests/Describing/SqlServer/SqlServerSessionProofTests.cs:411`, `DescribeAsync_UpdateInsertedKeptByTheWhere_AsksTheTargetOnceForTheProofAndTheMatch`: the `lost` row's `nullable` is never asserted.
- `SqlSource.Tool.Tests/Describing/SqlServer/Proofs/ColumnProofsOutputTests.cs:433`, `Output_ReviewCases_StayNullable`: no view or computed target (elsewhere, `Output_NoStoredColumnOfTheTarget_StaysNullable`); the name refers to an unnamed review.
- `SqlSource.Tool.Tests/Describing/SqlServer/Proofs/ExpressionProofsTests.cs:440`, `Of_EveryForm_ProvedByBothReadings`: LAG and LEAD are left out (elsewhere, in the same file).
- `SqlSource.Tool.Tests/Planning/RunPlannerErrorTests.cs:320`, `Plan_TwoClaimsWithTwoOutputs_NameTheGreaterInAMessage`: the diagnostic ids are not asserted.
- `SqlSource.Tool.Tests/Watching/PollingFolderWatcherTests.cs:192`, `Poll_NotRecursiveIgnoredFolderCreated_RaisesCreatedFolder`: no test deletes an ignored folder under a watch that is not recursive.
- `SqlSource.Tool.Tests/Realistic/RealisticClaimsTests.cs:8`, `Parse_PathOutsideCases_Throws`: the message is not checked to name the class.

## Why it exists

Each copy was written beside a working first one, and each comment was written for a test that later changed, or claimed what a sibling test checks.  The review records them rather than changing a test, so its pull request changes no test's data, cases or name.

## Impact

Low.  A change to one copy that misses the others leaves tests that pass without checking what they did, as item 12 shows, and a reader who trusts a test's name or comment over its assertions takes for covered a case that is not.

## Proposed fix

- Items 1, 12, 14 to 16: share the copies through a static helper of the folder, or of `DatabaseTests/TestHarness` where the projects differ, and name `BatchWriter.ChunkSize` where the project sees it.
- Item 4: one `.editorconfig` section for `tests/DatabaseTests/**.cs`, and drop the attributes.
- Item 17: share the accounts.
- Each gap: add the assertion the comment once claimed, or leave it to the test named "elsewhere", and rename a test whose name still claims more.

## Trigger

A change to any of the copies, or a test that a gap above lets pass wrongly.
