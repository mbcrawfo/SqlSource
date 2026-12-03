# TD-0135 - Tests that check less than their comment said

## Problem

The maintainability review of 2026-12-02 read every test's comments against its assertions.  A checker confirmed each location below.  Paths are under `tests/`.

### Tests that check less than their comment said

The review corrected each comment to say what the assertions check.  These 45 gaps remain.  "Elsewhere" marks a claim that another test checks, so that only the comment was wrong.

- `DatabaseTests/Postgres/Describer/Walk/WalkTests.cs:219`, `DescribeAsync_GatedQuery_LeavesNoStatementAndThePlanCacheModeAsOpenReadIt`: of the settings `open` reads, only `plan_cache_mode` is read back; `search_path` and `standard_conforming_strings` are not.
- `DatabaseTests/SqlServer/Describer/ProofTests.cs:1169`, `Set_AnsiWarningsOff_OverflowIsNull`: no run sets `ARITHABORT ON`, so `ANSI_WARNINGS ON` with it is not checked.
- `DatabaseTests/SqlServer/EndToEnd/StreamingQueryTests.cs:183`, `StreamAccounts_DisposedBeforeTheFirstRow_OpensNothing`; `DatabaseTests/SqlServer/EndToEnd/BatchQueryTests.cs:89`, `InsertNote_Empty_ReturnsEmptyAndLeavesTheConnectionClosed`; and `DatabaseTests/SqlServer/EndToEnd/SynchronousBatchTests.cs:115`, `InsertNoteSync_Empty_ReturnsEmptyAndLeavesTheConnectionClosed`: each checks that the connection is closed after, which an open and a close would also give; none records that nothing opened it.
- `DatabaseTests/SqlServer/EndToEnd/OpenConnectionTests.cs:389`, `InsertNoteCallerOpens_OpenConnection_RestoresTheSessionsIsolationLevel`: the level before and after is the same, so a transaction that never changed it passes too.
- `SqlSource.Repository.Tests/Documentation/InboundSiteReferenceTests.cs:107`, `References_OfTheRepository_AreFound`: requires a reference of two forms only, not one of every form `References` reads.
- `SqlSource.Tests/GeneratorFolderTests.cs:10`, `GeneratorFolder_Files_AreAllTestClasses`: checks file names end in `Tests.cs`, not that each file is a test class; the name still claims more.
- `SqlSource.Tests/Generation/Converters/ConverterReaderTests.cs:14`, `Run_ConvertersInAnExtensionBlock_ReportsSqlsrc277AtEachMethod`: nothing asserts that `GetId` gets no method.
- `SqlSource.Tests/Generation/Methods/MethodArgumentsTests.cs:83`, `Of_BatchMethod_TakesTheItemsAsParameters`: never checks that no new name is reserved.
- `SqlSource.Tests/Generation/Placement/TypePlacementTests.cs:521`, `Of_NestedClassMadePublicByAnotherQuery_IsUsable`: checks a class made protected; the name still says public.
- `SqlSource.Tests/Generation/Repositories/HeldFactoryReaderTests.cs:1020`, `Read_Holder_SaysWhetherItCanBeNull`: no class holder among the rows (elsewhere, `Read_ExplicitImplementation_IsCastFromEachHolderOfItsClass`).
- `SqlSource.Tests/Generation/Repositories/HeldFactoryReaderTests.cs:1986`, `Read_ImplementationThatANewMemberHides_IsReachedThroughTheInterface`: `Location` is never checked (the property and default cases are elsewhere).
- `SqlSource.Tests/Generation/Types/MappedTypes/TransitivePackageAssembliesTests.cs:42`, `Of_EscapedEntry_IsDecoded`: `%23` alone is decoded only elsewhere, in `Of_Entries_AreDecodedSortedAndDistinct`.
- `SqlSource.Tests/Generator/CachingTypeTests.cs:323`, `Run_ColumnTypesOfAFolderFileEdited_RetypesOnlyThatFoldersFile`: nothing reads the mapped types.
- `SqlSource.Tests/Generator/CollectionMethodTests.cs:318`, `Run_QueryWithAList_CompilesTheCollectionMethod`: the list's count, check and SQL per item are not checked.
- `SqlSource.Tests/Generator/ConverterCompileTests.cs:16`: no query of the shape `none` is compiled.
- `SqlSource.Tests/Generator/GeneratorParameterLevelTests.cs:91`, `Run_ReservedTokenInAKeptComment_IsReportedAndTheFileGivesNoMembers`: no row for `SettingLevel.Query`.
- `SqlSource.Tests/Generator/RepositoryDiagnosticsTests.cs:345`, `Run_DefaultVisibilityReachableAsProtectedWithModels_ReportsSqlsrc123`: nothing checks that the models are still generated.
- `SqlSource.Tests/Parsing/SqlFileParserParameterTests.cs:1106`, `Parse_SqlServerNegatedListInAWindowedAggregate_HasNone`: elsewhere, `Parse_SqlServerListThatTakesAnEmptyForm_HasNone`.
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
- `SqlSource.Tool.Tests/Planning/RunPlannerErrorTests.cs:321`, `Plan_TwoClaimsWithTwoOutputs_NameTheGreaterInAMessage`: the diagnostic ids are not asserted.
- `SqlSource.Tool.Tests/Watching/PollingFolderWatcherTests.cs:193`, `Poll_NotRecursiveIgnoredFolderCreated_RaisesCreatedFolder`: no test deletes an ignored folder under a watch that is not recursive.
- `SqlSource.Tool.Tests/Realistic/RealisticClaimsTests.cs:8`, `Parse_PathOutsideCases_Throws`: the message is not checked to name the class.

## Why it exists

Each comment was written for a test that later changed, or claimed what a sibling test checks.  The review records them rather than changing a test, so its pull request changes no test's data, cases or name.

## Impact

Low.  A reader who trusts a test's name or comment over its assertions takes for covered a case that is not.

## Proposed fix

- Each gap: add the assertion the comment once claimed, or leave it to the test named "elsewhere", and rename a test whose name still claims more.

## Trigger

A test that a gap above lets pass wrongly.
