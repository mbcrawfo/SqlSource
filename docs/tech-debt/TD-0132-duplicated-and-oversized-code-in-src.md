# TD-0132 - Duplicated and oversized code in `src/`

## Problem

The maintainability review of 2026-12-02 read `src/SqlSource` and `src/SqlSource.Tool` for duplicated logic, dead members, over-long types and methods, and conventions that differ for one concept.  A checker confirmed each location below.  The paths are from `src/`.

1. **The tool copies constants the generator owns.**  6 literals in 3 files, against `src/AGENTS.md`'s rule that the tool shares the generator's code.  On a case-sensitive file system, `WatchSet` takes a `SqlSource.json` for the settings file, ignoring case where `ListedSettingsFile.IsSettingsFile` is ordinal, and runs a pass for a file the build does not read.
   - [`SqlSource.Tool/Watching/WatchSet.cs:24`](../../src/SqlSource.Tool/Watching/WatchSet.cs) `SettingsFileName`, against `SqlSource/SettingsFiles/SettingsFile.cs:32` `FileName`
   - `WatchSet.cs:25` `SidecarSuffix`, against `SqlSource/Generation/Paths/SqlPath.cs:23` `SidecarExtension`
   - `WatchSet.cs:205` `EndsWith(".sql", ...)`, against `SqlPath.IsSqlFile`
   - [`SqlSource.Tool/PathToken.cs:19`](../../src/SqlSource.Tool/PathToken.cs) `".sql"`, against `SqlPath.SqlExtension`
   - [`SqlSource.Tool/Planning/AttributeReader.cs:36`](../../src/SqlSource.Tool/Planning/AttributeReader.cs) `ShortName` and `:38` `LongName`, against `SqlSource/Generation/AttributeSource.cs:29` `AttributeMetadataName`
2. **The driver probes each keep their own version helpers**, beside `Versions`, "the one rule for reading a number out of a version", and `DriverProbes`:
   - the newest referenced assembly: [`Generation/Types/Drivers/NpgsqlProbe.cs:82-92`](../../src/SqlSource/Generation/Types/Drivers/NpgsqlProbe.cs) and [`LibraryProbe.cs:235-245`](../../src/SqlSource/Generation/Types/Drivers/LibraryProbe.cs)
   - the first three parts as text: `NpgsqlProbe.cs:65-74` and `LibraryProbe.cs:289-295`
   - `"of an unknown version"`: `SqlClientProbe.cs:79`, `NpgsqlProbe.cs:67` and `LibraryProbe.cs:67`
   - a second parser, `LibraryProbe.NumbersOf` at `:269-285`, beside `Versions.LeadingMajor`
3. **A query's `DescribeRequest` is built by hand at 7 sites**, though replay must build the same request as `describe`: [`SqlSource.Tool/Describing/DatabaseRuns.cs:226-230`](../../src/SqlSource.Tool/Describing/DatabaseRuns.cs), [`SqlSource.Tool/Bundles/BundleReplay.cs:262`](../../src/SqlSource.Tool/Bundles/BundleReplay.cs), and in tests `SqlSource.Tool.Tests/RenamingBundles.cs:72`, `SqlSource.Tool.Tests/Bundles/DiagnoseBundlesTests.cs:132`, `SqlSource.Tool.Testing/DescribeRequests.cs:49`, `SqlSource.Tool.Testing/Realistic/RealisticDescribe.cs:53` and `SqlSource.Tool.Testing/Fixtures/FixtureReplay.cs:85`.
4. **The library converter classes copy their builders**, and `Generation/AGENTS.md` tells a new library to add a class beside them:
   - `BuildEdges`: [`Generation/Converters/JsonConversions.cs:77-101`](../../src/SqlSource/Generation/Converters/JsonConversions.cs) and [`NodaTimeConversions.cs:69-93`](../../src/SqlSource/Generation/Converters/NodaTimeConversions.cs)
   - `BuildSource`: `JsonConversions.cs:103-136`, `NodaTimeConversions.cs:95-125`, and the same opening at [`NetTopologySuiteConversions.cs:88-91`](../../src/SqlSource/Generation/Converters/NetTopologySuiteConversions.cs)
   - `ShortNameOf`: `JsonConversions.cs:142` and `NodaTimeConversions.cs:140`
5. **The extensions of a run's unit, `.sln`, `.slnx` and `.csproj`, are listed in 5 files** that no test ties together: [`SqlSource.Tool/Projects/RunUnitFinder.cs:93-94`, `:100`](../../src/SqlSource.Tool/Projects/RunUnitFinder.cs), `Projects/SolutionReader.cs:53`, `Watching/WatchSet.cs:47`, `Logging/RunLogFile.cs:44-46` and `PathToken.cs:16-18`.
6. **`RegisterMethodSources` takes 12 parameters unpacked from two records the caller holds**, and is 201 lines: [`SqlSource/SqlSourceGenerator.cs:910-1110`](../../src/SqlSource/SqlSourceGenerator.cs), called at `:67-80`, while `CheckSidecars` (`:52`) takes its record whole.  `ReportDrivers` (`:56`) and `ReportProblems` (`:57-64`) unpack the same records.
7. **`MethodPlanner` is 1,605 lines** and holds two clusters that read no plan state, in [`Generation/Methods/MethodPlanner.cs`](../../src/SqlSource/Generation/Methods/MethodPlanner.cs):
   - what takes a method's name (SQLSRC274, SQLSRC275, SQLSRC035), about 230 lines in 11 members: `TakenInTheType` `:176`, `HiddenSourceReason` `:992`, `FindTakenBySource` `:1022`, `FindFinalizeProblems` `:1198`, `FindTakenReason` `:1242`, `FindTakenInExtensionClass` `:1267`, `FindTakenOnType` `:1280`, `FindTakenByInterface` `:1316`, `InterfaceDisplayName` `:1330`, `DisplayNameOf` `:1338` and `HasTypeParameter` `:1351`
   - the libraries a type uses, about 150 lines in 7 members: `AddUnavailableLibraries` `:785`, `LibraryName` `:820`, `AddUsedLibraries` `:833`, `AddProperties` `:864`, `Add` `:883`, `ToValues` `:901` and `AddConversionLibraries` `:1460`
8. **The `.env` search uses another path comparer and copies a path helper.**  [`SqlSource.Tool/DotEnv/DotEnvSearch.cs:159-160`](../../src/SqlSource.Tool/DotEnv/DotEnvSearch.cs), used at `:132`, compares paths case-sensitively off Windows, where `RunProjects.PathComparer` (`Projects/RunProjects.cs:22`) always ignores case.  So on macOS, `NotRead` can take a unit folder spelled in another case for another folder.  Its `Normalize` (`:175`) equals `Watching/RepositoryFolders.cs:51`.
9. **The relaxed JSON encoder options are declared 7 times**, 5 of them with nothing else, though `JsonFile.Options` is "the options of every JSON file the tool writes": [`SqlSource.Tool/ReplayCommand.cs:49-52`](../../src/SqlSource.Tool/ReplayCommand.cs), `Bundles/EntryDifferences.cs:39-42`, `Bundles/ReplayLines.cs:29-32`, `Describing/Capture/CaptureJson.cs:42-45` and `Logging/RunLogFile.cs:52`.  Besides those, `Describing/Capture/JsonFile.cs:16-17` and `CaptureJson.cs:53-59` set other options too.
10. **The two statement readers of the SQL Server proofs copy their 17-line prologue**, the boundary that the Proofs AGENTS.md says must prove nothing when misread: [`SqlSource.Tool/Describing/SqlServer/Proofs/SelectStatement.cs:51-67`](../../src/SqlSource.Tool/Describing/SqlServer/Proofs/SelectStatement.cs) and `OutputStatement.cs:102-118`.
11. **A library's display name lives in the planner**: `MethodPlanner.LibraryName` (`:820-827`), also called by `Generation/Methods/SettingsFileLibraryUse.cs:64`.  The same names are literals in `Generation/Types/Drivers/LibraryProbe.cs` at `:60`, `:62`, `:144` and `:153`.
12. **2 dead members**: `Proof.Shifted` ([`SqlSource.Tool/Describing/SqlServer/Proofs/Proof.cs:33-34`](../../src/SqlSource.Tool/Describing/SqlServer/Proofs/Proof.cs)), which only its own test calls, and `TypeEmitter.Header` ([`Generation/Emitting/TypeEmitter.cs:30-31`](../../src/SqlSource/Generation/Emitting/TypeEmitter.cs)), which nothing calls.
13. **Two catch blocks of a query method write the same rolled-back tail**: [`Generation/Emitting/QueryMethods/ExecutionCapabilityWriter.cs:376-396`](../../src/SqlSource/Generation/Emitting/QueryMethods/ExecutionCapabilityWriter.cs) and `:448-469`.
14. **The two frame stacks of `SqlListUses` grow their pooled array the same way**: [`Parsing/SqlListUses.Places.cs:685-697`](../../src/SqlSource/Parsing/SqlListUses.Places.cs) and `Parsing/SqlListUses.Conditions.cs:473-479`.

## Why it exists

Each copy was written beside a working first one as the code grew, and no check compares them.  The review records them rather than refactoring them, so its pull request changes no behaviour.

## Impact

Low, and Medium for items 1, 3, 5 and 8.  A change to one copy that misses the others makes the tool and the generator disagree on a file, makes replay describe a different input than `describe`, or makes the watch miss a new kind of unit.  Item 8 can already list a read `.env` file as not read on macOS.  The long members slow every change to the planner and the generator's entry point.

## Proposed fix

1. Use `SettingsFile.FileName` or `ListedSettingsFile.IsSettingsFile`, `SqlPath.SidecarExtension`, `SqlPath.IsSqlFile` and `SqlPath.SqlExtension`, and derive the attribute's names from one constant of `AttributeSource`.
2. Move the newest referenced version, the three-part text and the unknown-version text into `DriverProbes`, and `NumbersOf` into `Versions` as a sibling of `LeadingMajor`.
3. Add `SampleSql.RequestOf(SqlQuery, SqlDialect)` and call it at all 7 sites; `Describers/` stays free of the run's steps.
4. Share `BuildEdges` and `BuildSource` through one helper of `Converters/` over one edge shape that carries the nullable return and the body.
5. Put the extensions on `RunUnitFinder` and spread them into the other four lists.
6. Make `RegisterMethodSources`, `ReportDrivers` and `ReportProblems` take the records whole.  Optionally split the outputs from `:1061` on into a method of their own.
7. Move the two clusters to `Methods/MethodNameChecks.cs` and `Methods/MethodLibraries.cs`.
8. Use `RunProjects.PathComparer` in `DotEnvSearch`, or state why `.env` files differ, and keep one `Normalize`.
9. Add compact and value options to `JsonFile` and read them at the five plain copies; the output does not change.
10. Read the prologue in one method of `SelectStatement` that both readers call.
11. Move `LibraryName` beside `LibraryProbe` and use it there.
12. Delete both members, with `Proof.Shifted`'s test.
13. Write the tail in one private method; the golden corpus shows the text is unchanged.
14. Share one generic `Grow<T>` in `SqlListUses.cs`.

## Trigger

A change to any of the copies, the next library converter, a new kind of run unit, or the next change to `MethodPlanner` or `RegisterMethodSources`.
