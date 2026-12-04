# 1-1a The dark switch Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `SqlSourceUnreleasedEngines` reaches the generator's parse and the tool's plan as a value, `SqlDescribableDialects` answers through it, a parsed file says which engine describes it, and nothing any file produces changes.

**Architecture:** A value type `UnreleasedEngines` is passed, never defaulted, from two gates (the generator's `FileParseInput`, the tool's `ClaimedFile`) into the parse, which records `ParsedSqlFile.Engine`.  Everything after a gate reads `Engine`, or `OwnEngineOf`/`GateOf` for a dialect that already passed one.  Two golden cases, recorded before any change under `src/`, prove the output is unchanged.

**Tech Stack:** C# (Roslyn incremental generator, `netstandard2.0`), MSBuild props/targets, xUnit v3 + Shouldly.

**Spec:** `docs/superpowers/specs/2026-12-03-mysql-mariadb-1-1a-dark-switch-design.md` (read it whole; this plan argues from it).  Epic: `docs/superpowers/specs/2026-12-03-mysql-mariadb-epic-design.md`, "The dark switch".

## Global Constraints

- No parameter of type `UnreleasedEngines` has a default value, anywhere (review of 2026-12-04).  `UnreleasedEngines.Off` is written out at each call.
- `UnreleasedEngines.Holds` is a `switch` over `DatabaseEngine` with an arm per member and a throwing default (`UnexpectedEnumValueException.Of`); it returns false for `PostgreSql` and `SqlServer`.
- `SqlDescribableDialects.OwnEngineOf` holds the one switch over `SqlDialect`; the other members derive from it.
- No file under `tests/SqlSource.Tests/Generator/Golden/`, `tests/SqlSource.Tool.Tests/Fixtures/`, the templater's corpus or any sidecar changes after Task 1's commit.
- Nothing under `site/`, `examples/`, `README.md` or `src/SqlSource.Tool/README.md`.  No document a user reads names the property.
- A manifest of a project without the property is byte for byte today's; the format stays version 2.
- Merged code differs from the spec in one place: 0-4b has merged, so `ReplayLines.IsDecision` no longer reads `SqlDescribableDialects` and is not touched.
- Commands run in a login shell (`zsh -lc '…'`).  `./format.sh` before validating.  Commits end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus

- A property value of `True`, ` true `, `1`, empty or absent: only `true` ignoring case is on (no trim, as `PublicExceptions.Read`).  Task 2 tests it.
- A `mysql` file whose header marker names `postgres`, and the reverse: `Engine` comes from the dialect the file was *read by* (`result.DialectChoice`), not the chain's.  Task 3 tests it.
- Two projects claiming one file with different switch values: the first claimer decides.  Task 4 tests it through `ClaimedFile`.
- An edit to a `.sql` file must not re-run the switch's provider (caching test, Task 3).
- A `mysql` type-override key in a header (`int4=long`) is still read by PostgreSQL's rules with the switch on, since no engine is held yet.  Task 1's golden case pins it.

---

### Task 1: The record of today (`unreleased-off` golden cases)

**Files:**
- Modify: `tests/SqlSource.Testing/Generator/Corpus/QueryMethodCorpus.cs` (new list and `RunCase`/names), new partial file `tests/SqlSource.Testing/Generator/Corpus/CorpusUnreleasedScenarios.cs`
- Modify: `tests/SqlSource.Tests/Generator/QueryMethodCorpusTests.cs`
- Create: `tests/SqlSource.Tests/Generator/Golden/unreleased-off/mysql.txt`, `.../mariadb.txt` (written by `SQLSOURCE_UPDATE_GOLDEN=1`)
- Modify: `tests/README.md` ("The golden corpus of query methods": the two cases)

**Nothing under `src/`.  This is the unit's first commit.**

**Interfaces:**
- Produces: `QueryMethodCorpus.UnreleasedOff : IReadOnlyList<(string Name, Func<GeneratorRun> Run)>` with names `unreleased-off/mysql` and `unreleased-off/mariadb`; `QueryMethodCorpus.RunCase(name)` runs them too; `QueryMethodCorpusTests.CaseNames` yields them with trait `engine` = `unreleased-off`, and `GoldenFolder_EveryFile_IsACase` counts them.

- [ ] **Step 1:** Write the scenario, one run per dialect (`mysql`, `mariadb`), no MSBuild property, built from the harness the engine rows use (`GeneratorHarness`, `MethodRuns.Source`-style source; read `CorpusEngine.Run` and copy its compile path without a `CorpusEngine`):
  - four types, one per output (`sql`, `models`, `methods`, `repository`), each claiming its own file of two queries, under the dialect (settings file `{"dialect": "<d>"}` or header `-- dialect:`; pick the way the corpus already sets a dialect);
  - the `sql` file's header holds `-- type-override: int4=long` and `-- type-override: text[]=string[]` (check the marker's syntax in `SqlMarkerScope`);
  - the `methods` file: one query with a parameter in two spellings (e.g. `@id` and `:id` / `@Id`, whichever the parser reads as one parameter in two spellings for the family's dialects) and one with a list parameter under `NOT` inside an aggregate (e.g. `SELECT COUNT(*) FILTER…` is postgres-only; use `SELECT SUM(CASE WHEN NOT (id IN (@ids)) THEN 1 END) FROM users`);
  - beside the `models` file, `Sidecars.HandEdited` with one entry of its first query: `engine` the dialect's name, no `describerRevision`, `toolVersion` `0.1.0`, type objects holding `name` alone.  If `HandEdited`/`SidecarWriter` cannot write that (toolVersion is fixed to `PackageVersion.Prefix`; a type may need more keys), use `Sidecars.Raw` with the JSON text and say so in a comment;
  - a fifth file at `models`, header `-- dialect: postgres`, whose sidecar's one entry has `engine` the dark engine's name.
- [ ] **Step 2:** Run `SQLSOURCE_UPDATE_GOLDEN=1 dotnet test tests/SqlSource.Tests --filter-class "*QueryMethodCorpusTests"` (xUnit v3 syntax as `tests/README.md` gives it); then run without the variable: PASS.  Read both golden files: they must show today's behaviour (`SQLSRC209` on the `models`/`methods`/`repository` queries, the postgres file's entry passed over or reported as today).
- [ ] **Step 3:** Update `tests/README.md`; `./format.sh`; `./pre-commit-validation.sh`; commit `test: record what a mysql and a mariadb file give today`.

### Task 2: `UnreleasedEngines` and `SqlDescribableDialects`

**Files:**
- Create: `src/SqlSource/Parsing/UnreleasedEngines.cs`, `tests/SqlSource.Tests/Parsing/UnreleasedEnginesTests.cs`
- Modify: `src/SqlSource/Parsing/SqlDescribableDialects.cs`, `tests/SqlSource.Tests/Parsing/SqlDescribableDialectsTests.cs`

**Interfaces (Produces):**
```csharp
internal readonly record struct UnreleasedEngines(bool On)
{
    public const string PropertyName = "SqlSourceUnreleasedEngines";
    public static UnreleasedEngines Off { get; }            // new(false)
    public static UnreleasedEngines Of(string? value);      // On iff string.Equals(value, "true", OrdinalIgnoreCase)
    public static bool Holds(DatabaseEngine engine);        // switch, false for both members
}
// SqlDescribableDialects
ImmutableArray<SqlDialect> All(UnreleasedEngines unreleased);   // cached per value: two static arrays
bool Contains(SqlDialect dialect, UnreleasedEngines unreleased);
DatabaseEngine EngineOf(SqlDialect dialect, UnreleasedEngines unreleased);          // own engine when Contains, else PostgreSql
DatabaseEngine? DescribingEngineOf(SqlDialect dialect, UnreleasedEngines unreleased); // own engine when Contains, else null
DatabaseEngine? OwnEngineOf(SqlDialect dialect);       // the one switch over SqlDialect; null but postgres, mssql
UnreleasedEngines GateOf(SqlDialect dialect);          // On iff OwnEngineOf(d) is { } e && Holds(e)
SqlDialect DialectOf(DatabaseEngine engine);           // unchanged
```
The old `All` property and one-argument `Contains`/`EngineOf` stay, marked `// Removed by task 4` in a comment, until their callers move (Tasks 3, 4); Task 4 deletes them.

- [ ] **Step 1: Tests.** `UnreleasedEnginesTests`: `Of("true")`, `Of("TRUE")`, `Of("True")` are on; `Of(null)`, `Of("")`, `Of("1")`, `Of(" true")` are off; `Off.On` is false; `Holds` is false for each of `DatabaseEngines.All`.  `SqlDescribableDialectsTests`: `All_Dialects_ArePostgresAndSqlServer` keeps its name and asserts `All(UnreleasedEngines.Off)`; for every `SqlDialect` × {Off, On}: `Contains`, `EngineOf`, `DescribingEngineOf` agree between Off and On, and `DescribingEngineOf(d, v) == (Contains(d, v) ? OwnEngineOf(d) : null)`; `OwnEngineOf(DialectOf(e)) == e` for each engine and null for every other dialect; `GateOf(d)` is Off for every dialect.
- [ ] **Step 2:** Run them: FAIL (compile).  Implement.  Run: PASS.  Run `tests/SqlSource.Tests` whole: PASS.
- [ ] **Step 3:** `./format.sh`; validate; commit `feat: the dark switch as a value, and the dialects that answer through it`.

### Task 3: Gate one, the generator's parse

**Files:**
- Modify: `src/SqlSource/build/SqlSource.props` (fifth `CompilerVisibleProperty`, and its sentence in the comment: the switch of engines not yet released, read by the generator and the tool, removed at launch; it names no engine), `src/SqlSource/SqlSourceGenerator.cs` (`ParseFiles` provider, `ReportDrivers`/`UsesEntriesOf`), `src/SqlSource/Generation/TrackingNames.cs` (`UnreleasedEngines`), `src/SqlSource/Generation/FileParseInput.cs`, `SqlFileReader.cs`, `ParsedSqlFile.cs`, `src/SqlSource/Parsing/SqlFileParser.cs`, `Parsing/Markers/SqlMarkerScope.cs`, `Generation/Sidecars/SidecarChecker.cs`, `Generation/Methods/MethodPlanner.cs`, `Generation/Types/QueryTyper.cs`, `Generation/Models/TypeModels.cs`
- Modify every caller in tests: `rg -l 'SqlFileParser\.Parse\(|SqlFileReader\.Read\(|FileParseInput\.Resolve\(' tests src` (recount; the spec's table is of `4f58251a`).  `Sidecars` of `tests/SqlSource.Testing` and `UserDocsSamplesTests` pass `UnreleasedEngines.GateOf(dialect)`; `FixtureReplay` passes `GateOf` of the fixture's dialect; every other test passes `UnreleasedEngines.Off`.
- Modify: `tests/SqlSource.Testing/Generator/TestOptionsProvider.cs` (comment: five properties), the test that lists the props' properties (`tests/SqlSource.Tests/Package/BuildFileTests.cs` or wherever `rg CompilerVisibleProperty tests` finds it)
- Tests: `tests/SqlSource.Tests/Generation/FileParseInputTests.cs`, a caching test beside the existing ones (`rg -l CachingScene tests/SqlSource.Tests`), `tests/SqlSource.Tests/Generation/SqlFileReaderTests.cs`

**Interfaces:**
- Consumes: Task 2's members.
- Produces: `FileParseInput(AdditionalText File, string? NormalizedPath, SqlDialectChoice Dialect, bool CommentsWanted, UnreleasedEngines Unreleased)`; `FileParseInput.Resolve(AdditionalText file, string? normalizedPath, SettingsChain chain, UnreleasedEngines unreleased)`; `SqlFileReader.Read(AdditionalText file, string? normalizedPath, SqlDialectChoice dialect, bool commentsWanted, UnreleasedEngines unreleased, CancellationToken)`; `SqlFileParser.Parse(string text, string fileName, UnreleasedEngines unreleased, SqlDialectChoice dialect = default, bool commentsWanted = false)`; `Parser(…, UnreleasedEngines unreleased, …)`; `ParsedSqlFile.Engine : DatabaseEngine?` (last positional member) = `DescribingEngineOf(result.DialectChoice.Dialect, unreleased)`.

- [ ] **Step 1: Tests first.**  `FileParseInputTests`: a generator run with `SqlSourceUnreleasedEngines=true` gives a `FileParseInput` whose `Unreleased.On` is true (read the tracked step's output, as the existing tests read `TrackingNames.FileParseInput`); a run without it, Off.  A test that for one file of each of `postgres`, `mssql`, `mysql`, `mariadb`, `ansi`, a run with the property gives the same generated sources and diagnostics as one without.  `SqlFileReaderTests`: `Engine` is `PostgreSql` for a `postgres` file, `SqlServer` for `mssql`, null for `mysql`, and for a file whose chain says `mysql` but whose header says `-- dialect: postgres`, `PostgreSql`.  Caching: an edit to a `.sql` file leaves the `UnreleasedEngines` step `Cached`/`Unchanged`.
- [ ] **Step 2:** Run: FAIL.  Implement:
  - `ParseFiles` gains `context.AnalyzerConfigOptionsProvider.Select(static (o, _) => UnreleasedEngines.Of(<build_property.SqlSourceUnreleasedEngines>)).WithTrackingName(TrackingNames.UnreleasedEngines)`, combined into the `FileParseInput` step (`sqlFiles.Combine(settingsFiles).Combine(unreleased)`).  Read the option as `PublicExceptions.Read` does (a `Read(AnalyzerConfigOptions)` helper on `UnreleasedEngines` is acceptable if `Parsing/` may see `Microsoft.CodeAnalysis.Diagnostics`; otherwise read it in the generator and call `Of`).
  - `SqlMarkerScope.Engine` → `SqlDescribableDialects.EngineOf(rules.Dialect, unreleased)` (constructor parameter).  `PlanTemplating` passes `UnreleasedEngines.Off`.
  - `SidecarChecker.CanCheckQueries` reports `SQLSRC209` when `file.Engine is null`; `HasTypeMap` asks the same.  `MethodPlanner` (both places) skips `Engine is null` and uses `Engine.Value`; `QueryTyper.Type` and `TypeModels` read `file.Engine` (they only see files with usable entries; if `Engine` can be null there, use the old fallback `?? DatabaseEngine.PostgreSql` and say why in a comment).  `UsesEntriesOf` compares `files[index].Engine == engine` and takes the `DatabaseEngine`, not a dialect; `ReportDrivers` no longer calls `DialectOf`.
- [ ] **Step 3:** Run `tests/SqlSource.Tests` whole and `tests/SqlSource.Repository.Tests`: PASS, with no golden file, templater corpus case or sidecar changed (`git status --short tests` shows only `.cs` files).
- [ ] **Step 4:** `./format.sh`; validate; commit `feat: the generator's parse reads the dark switch`.

### Task 4: Gate two, the tool's plan, and the pins for 1-1b

**Files:**
- Modify: `src/SqlSource/build/SqlSource.targets` (`SqlSourceWriteManifest`: `<SqlSourceManifestLine Include="SqlSourceUnreleasedEngines=true" Condition="'$(SqlSourceUnreleasedEngines)' == 'true'" />` right after the `SqlSourceBuildFolders=` line; the comment says it is written only when on), `src/SqlSource.Tool/Projects/ProjectManifest.cs` (`public UnreleasedEngines Unreleased { get; init; }` — no default initializer is fine since `default` is Off, but prefer `required`), `ManifestReader.cs` (key `SqlSourceUnreleasedEngines` → `UnreleasedEngines.Of(value)`), `src/SqlSource.Tool/Planning/RunPlanner.cs` (`ClaimedFile` gains `UnreleasedEngines Unreleased` from its manifest; `Parse` passes it to `Resolve` and `Read`; `PlanQuery` tests `parsed.Engine is null`), `Bundles/BundleReplay.cs` (`SQLSRC291` when `OwnEngineOf` is null; `Read` gets `GateOf(choice.Dialect)`), `Bundles/BundleDescribers.cs` (`OwnEngineOf`), `Bundles/DiagnoseRun.cs` (switch on `OwnEngineOf`), `Describing/SampleSql.cs` (`OwnEngineOf(dialect) ?? DatabaseEngine.PostgreSql`, doc comments no longer cite `All`), `tests/SqlSource.Tool.Testing/Fixtures/FixtureReplay.cs` (`GateOf`)
- Delete: the old `All` property and one-argument `Contains`/`EngineOf` from `SqlDescribableDialects`; move remaining test callers (`SidecarTests`, `SidecarEnginesTests`, `DescriberRevisionGuardTests`, `DescriberTests`) to `All(UnreleasedEngines.Off)` / `OwnEngineOf`.  `src/SqlSource/Settings/DatabaseEngine.cs`'s comment names `OwnEngineOf`.
- Tests: `tests/SqlSource.Tool.Tests/Projects/ManifestTargetTests.cs`, a `ManifestReader` test file beside it, `tests/SqlSource.Tool.Tests/Planning/GeneratorParityTests.cs`, a `RunPlanner` test, a `RunDecisions` test, a `BundleReplay` test, a `SampleSql` test (find each existing file with `rg -l`).

**Interfaces:**
- Consumes: Tasks 2 and 3.
- Produces: `ProjectManifest.Unreleased`; manifest line `SqlSourceUnreleasedEngines=true`.

- [ ] **Step 1: Tests first.**  `ManifestTargetTests`: with `SqlSourceUnreleasedEngines=true` the manifest has the line right after `SqlSourceBuildFolders=`; without it (and with `True`? — the target's condition is case-sensitive `== 'true'` in MSBuild, which compares ignoring case; assert `TRUE` writes it too, and `false`/absent writes none).  `ManifestReader` reads the line as on, its absence as off.  A planner test: two projects claim one file, the first with the switch on, the second off → the `ClaimedFile` (or the parsed file's input) carries On.  `GeneratorParityTests` gains a case with the switch on.  `SampleSql.Build` of a `mysql` query gives the text PostgreSQL's gives.  **Pins** (pass before and after, must not change): `RunPlanner` gives a `mysql` file `NotDescribable` and `SQLSRC209`; `RunDecisions` on a `postgres` file whose sidecar holds an entry with `engine` `mysql`, `describerRevision` 2 and the query's hash reports no `SQLSRC221` and describes the query again; `BundleReplay.Prepare` refuses a bundle of engine `mysql` with `SQLSRC291`.  Write the pins first and see them pass on the pre-change code.
- [ ] **Step 2:** Implement; run `tests/SqlSource.Tool.Tests` and `tests/SqlSource.Tests`: PASS, no fixture or golden file changed.  Run `tools/check-package.sh` if the validation does not: passes unchanged (if it lists manifest keys or props properties and fails, update its list and say so).
- [ ] **Step 3:** `./format.sh`; validate; commit `feat: the tool's plan reads the dark switch from the manifest`.

### Task 5: `DarkEngines`, release notes, and the documents

**Files:**
- Create: `tests/SqlSource.Repository/DarkEngines.cs`, `tests/SqlSource.Repository.Tests/DarkEnginesTests.cs` (place beside the project's other tests), `.github/release.yml`
- Modify: root `AGENTS.md` ("Pull requests" rule 3, the spec's text verbatim), `.github/workflows/README.md` (`publish.yml`: generated notes leave out `unreleased-engines`), `docs/architecture/generator.md` (pipeline: the provider and `ParsedSqlFile.Engine`; "How the dialect reaches the parse"; "The tool runs the same code": the planner reads `Engine`; each says phase 6 removes the switch), `docs/architecture/msbuild-and-manifest.md` (the property, the line, written only when on), `docs/architecture/tool.md` (the plan's gate; past it `OwnEngineOf`), `src/SqlSource/AGENTS.md` (five compiler-visible properties; the rule: a `UnreleasedEngines` parameter never has a default, and code past a gate reads `ParsedSqlFile.Engine` or `OwnEngineOf`, never the switch), `src/SqlSource/Parsing/AGENTS.md` (one bullet: `OwnEngineOf` holds the one switch over `SqlDialect`), `tests/README.md` (`DarkEngines`), the epic outline's units table (1-1a → `done`)

**Interfaces (Produces):**
```csharp
namespace SqlSource.Repository;
public sealed record DarkEngine(string Dialect, string DisplayName, string SiteFolder);
public static class DarkEngines
{
    public static IReadOnlyList<DarkEngine> All { get; }   // ("mysql","MySQL","mysql"), ("mariadb","MariaDB","mariadb")
    public static IReadOnlyList<string> Diagnostics { get; } // empty
    public static bool HoldsDialect(string dialect);         // ordinal
    public static bool HoldsDiagnostic(string id);
    public static bool HoldsSiteFolder(string folder);
}
```
(Check `site/` for the folder names the existing engines use, e.g. `site/postgres`, and match that form.)

- [ ] **Step 1:** `DarkEnginesTests`: each question true for a held text (`mysql`, `mariadb`, `MySQL`'s folder) and false for an unheld one (`postgres`, `SQLSRC209`, `sqlserver`).  Run: FAIL; implement; PASS.
- [ ] **Step 2:** `.github/release.yml`:
  ```yaml
  changelog:
    exclude:
      labels:
        - unreleased-engines
  ```
  Create the label: `gh label create unreleased-engines --repo mbcrawfo/SqlSource --description "A pull request of an engine not yet released; left out of release notes" --color 5319e7` (skip if `gh label list` has it).
- [ ] **Step 3:** The documents above.  Measure `AgentsFileTests` (root ≤ 16 KB, folders ≤ 8 KB, bullets ≤ 80 words) after syncing.
- [ ] **Step 4:** `./format.sh`; `./pre-commit-validation.sh`; commit `docs: the dark switch, DarkEngines and the release-notes label`.
