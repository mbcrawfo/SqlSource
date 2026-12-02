# TD-0132 - Duplicated and oversized code in `src/`

## Problem

The maintainability review of 2026-12-02 read `src/SqlSource` and `src/SqlSource.Tool` for duplicated logic, dead members, over-long types and methods, and conventions that differ for one concept.  A checker confirmed each location below.  The paths are from `src/`.  The items of the tool's side were fixed, so the numbers left are those of the generator.

2. **The driver probes each keep their own version helpers**, beside `Versions`, "the one rule for reading a number out of a version", and `DriverProbes`:
   - the newest referenced assembly: [`Generation/Types/Drivers/NpgsqlProbe.cs:82-92`](../../src/SqlSource/Generation/Types/Drivers/NpgsqlProbe.cs) and [`LibraryProbe.cs:235-245`](../../src/SqlSource/Generation/Types/Drivers/LibraryProbe.cs)
   - the first three parts as text: `NpgsqlProbe.cs:65-74` and `LibraryProbe.cs:289-295`
   - `"of an unknown version"`: `SqlClientProbe.cs:79`, `NpgsqlProbe.cs:67` and `LibraryProbe.cs:67`
   - a second parser, `LibraryProbe.NumbersOf` at `:269-285`, beside `Versions.LeadingMajor`
4. **The library converter classes copy their builders**, and `Generation/AGENTS.md` tells a new library to add a class beside them:
   - `BuildEdges`: [`Generation/Converters/JsonConversions.cs:77-101`](../../src/SqlSource/Generation/Converters/JsonConversions.cs) and [`NodaTimeConversions.cs:69-93`](../../src/SqlSource/Generation/Converters/NodaTimeConversions.cs)
   - `BuildSource`: `JsonConversions.cs:103-136`, `NodaTimeConversions.cs:95-125`, and the same opening at [`NetTopologySuiteConversions.cs:88-91`](../../src/SqlSource/Generation/Converters/NetTopologySuiteConversions.cs)
   - `ShortNameOf`: `JsonConversions.cs:142` and `NodaTimeConversions.cs:140`
6. **`RegisterMethodSources` takes 12 parameters unpacked from two records the caller holds**, and is 201 lines: [`SqlSource/SqlSourceGenerator.cs:910-1110`](../../src/SqlSource/SqlSourceGenerator.cs), called at `:67-80`, while `CheckSidecars` (`:52`) takes its record whole.  `ReportDrivers` (`:56`) and `ReportProblems` (`:57-64`) unpack the same records.
7. **`MethodPlanner` is 1,605 lines** and holds two clusters that read no plan state, in [`Generation/Methods/MethodPlanner.cs`](../../src/SqlSource/Generation/Methods/MethodPlanner.cs):
   - what takes a method's name (SQLSRC274, SQLSRC275, SQLSRC035), about 230 lines in 11 members: `TakenInTheType` `:176`, `HiddenSourceReason` `:992`, `FindTakenBySource` `:1022`, `FindFinalizeProblems` `:1198`, `FindTakenReason` `:1242`, `FindTakenInExtensionClass` `:1267`, `FindTakenOnType` `:1280`, `FindTakenByInterface` `:1316`, `InterfaceDisplayName` `:1330`, `DisplayNameOf` `:1338` and `HasTypeParameter` `:1351`
   - the libraries a type uses, about 150 lines in 7 members: `AddUnavailableLibraries` `:785`, `LibraryName` `:820`, `AddUsedLibraries` `:833`, `AddProperties` `:864`, `Add` `:883`, `ToValues` `:901` and `AddConversionLibraries` `:1460`
11. **A library's display name lives in the planner**: `MethodPlanner.LibraryName` (`:820-827`), also called by `Generation/Methods/SettingsFileLibraryUse.cs:64`.  The same names are literals in `Generation/Types/Drivers/LibraryProbe.cs` at `:60`, `:62`, `:144` and `:153`.
12. **A dead member**: `TypeEmitter.Header` ([`Generation/Emitting/TypeEmitter.cs:30-31`](../../src/SqlSource/Generation/Emitting/TypeEmitter.cs)), which nothing calls.
13. **Two catch blocks of a query method write the same rolled-back tail**: [`Generation/Emitting/QueryMethods/ExecutionCapabilityWriter.cs:376-396`](../../src/SqlSource/Generation/Emitting/QueryMethods/ExecutionCapabilityWriter.cs) and `:448-469`.
14. **The two frame stacks of `SqlListUses` grow their pooled array the same way**: [`Parsing/SqlListUses.Places.cs:685-697`](../../src/SqlSource/Parsing/SqlListUses.Places.cs) and `Parsing/SqlListUses.Conditions.cs:473-479`.

## Why it exists

Each copy was written beside a working first one as the code grew, and no check compares them.  The review records them rather than refactoring them, so its pull request changes no behaviour.

## Impact

Low.  A change to one copy that misses the others makes the driver probes disagree on a version's text, or a library's converters disagree on their edges.  The long members slow every change to the planner and the generator's entry point.

## Proposed fix

2. Move the newest referenced version, the three-part text and the unknown-version text into `DriverProbes`, and `NumbersOf` into `Versions` as a sibling of `LeadingMajor`.
4. Share `BuildEdges` and `BuildSource` through one helper of `Converters/` over one edge shape that carries the nullable return and the body.
6. Make `RegisterMethodSources`, `ReportDrivers` and `ReportProblems` take the records whole.  Optionally split the outputs from `:1061` on into a method of their own.
7. Move the two clusters to `Methods/MethodNameChecks.cs` and `Methods/MethodLibraries.cs`.
11. Move `LibraryName` beside `LibraryProbe` and use it there.
12. Delete it.
13. Write the tail in one private method; the golden corpus shows the text is unchanged.
14. Share one generic `Grow<T>` in `SqlListUses.cs`.

## Trigger

A change to any of the copies, the next library converter, or the next change to `MethodPlanner` or `RegisterMethodSources`.
