# 1-1a - The dark switch

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 1.  **Needs:** 0-2, 0-4a.  **Closes:** nothing; 1-1b closes what 0-2 leaves of G11 and T7.

## Goal

The switch exists and travels, and nothing is behind it yet.  `SqlSourceUnreleasedEngines` reaches the generator's parse and the tool's plan as a value, `SqlDescribableDialects` answers through that value, and a parsed file says which engine describes it.  No engine is dark yet, so on and off give the same output for every file, and the unit is proved by nothing changing.  It also records what a `mysql` and a `mariadb` file give today, and adds the list of dark things, which 1-3b needs with the property and should not wait for 1-1b for.

## Today

- **`SqlDescribableDialects`** (`Parsing/`) is static: `All`, `Contains`, `DialectOf`, and `EngineOf`, which gives PostgreSQL to every dialect but `mssql`.  0-2 will have built `All` from the enum and made `SidecarChecker.HasTypeMap` ask `Contains`.
  - Generator callers: `SqlMarkerScope.Engine`, the one for which the fallback is live, since it reads a type-override marker's keys; `SidecarChecker.CanCheckQueries` (`SQLSRC209`) and `HasTypeMap`; `MethodPlanner`, twice; `QueryTyper.Type`; `TypeModels`; `ReportDrivers` (`DialectOf`), whose `UsesEntriesOf` compares dialects.  All but the first read a `ParsedSqlFile`, which `SqlFileReader.Read` alone constructs; 0-4a will have replaced its `Dialect` by `DialectChoice`, so each reads `DialectChoice.Dialect`.
  - Tool callers: `RunPlanner.PlanQuery`, `BundleReplay.Plan`, `BundleDescribers.For`, `DiagnoseRun.RenameAndWriteAsync`, `SampleSql.Build`, and `ReplayLines.IsDecision`, whose read 0-4b removes.
- **A compiler-visible property.**  `build/SqlSource.props` lists four, each read in a named `Select` of the options provider, as `PublicExceptions.Read` is.  The parse goes through `FileParseInput.Resolve`, `SqlFileReader.Read` and `SqlFileParser.Parse`, whose `Parser` makes each `SqlMarkerScope` and serves `PlanTemplating`.
- **The tool.**  `ManifestReader` reads `key=value` lines into a `ProjectManifest` and passes over an unknown key.  `RunPlanner` plans a file once, under the first project that claims it (`ClaimedFile`), with the generator's two readers.
- **A sidecar is read whatever its file's dialect.**  `SidecarChecker.Check` calls `SidecarFileChecks.Read` apart from `CanCheckQueries`, so a `mysql` file's sidecar can report `SQLSRC237` and `SQLSRC240` beside `SQLSRC209`.  Its entries are never used.

## Design

### The value

`UnreleasedEngines`, in `src/SqlSource/Parsing/`, is the switch as a value and the one place that says which engines are dark.

```csharp
internal readonly record struct UnreleasedEngines(bool On)
{
    public const string PropertyName = "SqlSourceUnreleasedEngines";
    public static UnreleasedEngines Off { get; }          // default, written out at a call
    public static UnreleasedEngines Of(string? value);   // on for "true", ignoring case; else off
    public static bool Holds(DatabaseEngine engine);     // a switch; false for both members in this unit
}
```

It is always an argument, never a static, and **never a parameter with a default**: 6-5 deletes the type and the build lists every read, and until then no caller can read a held engine's file with the switch off by saying nothing.  A bare `bool` would say nothing at a call.  `Holds` is a switch that names each engine, so 1-1b's members fail the build there.

### `SqlDescribableDialects`

| Member | Answer |
|----|----|
| `All(UnreleasedEngines)` | `DialectOf` of each engine that counts, in the enum's order: every engine when on, those `Holds` does not hold when off. |
| `Contains(SqlDialect, UnreleasedEngines)` | Whether `All` holds it. |
| `EngineOf(SqlDialect, UnreleasedEngines)` | Whose rules read a type-override key: the dialect's own engine when `Contains`, else PostgreSQL. |
| `DescribingEngineOf(SqlDialect, UnreleasedEngines)` | New.  The dialect's own engine when `Contains`, else null. |
| `OwnEngineOf(SqlDialect)` | New, no switch, for code past a gate.  The inverse of `DialectOf`: null for a dialect with no engine, which here is every dialect but `postgres` and `mssql`. |
| `GateOf(SqlDialect)` | New.  The switch as a file of the dialect that passed a gate saw it: on when its own engine is one `Holds`.  Off for every dialect in this unit. |
| `DialectOf(DatabaseEngine)` | Unchanged, no switch: `ReportDrivers` asks it of every engine. |

`OwnEngineOf` holds the one switch over `SqlDialect`, and the rest derive from it, which keeps 0-2's guarantee.  With two engines, both values give two dialects.

### Gate one: the generator's parse

`SqlSource.props` shows the compiler a fifth property.  `ParseFiles` gains a provider, `UnreleasedEngines.Of` of the global option, with a tracking name, combined into the step that makes `FileParseInput`, which gains `Unreleased`.  Four members take the value as a required argument; `Parse` becomes `Parse(text, fileName, unreleased, dialect = default, commentsWanted = false)`.

| Member | Caller | Passes |
|----|----|----|
| `FileParseInput.Resolve` | `ParseFiles`; `RunPlanner.Parse` | the provider's; the owner `ClaimedFile`'s |
| | `TemplatingCorpus`, `FileParseInputTests` | `Off` |
| `SqlFileReader.Read`, the long overload | `RunPlanner.Parse` | the owner's |
| | `BundleReplay.Plan`; `FixtureReplay` of `tests/SqlSource.Tool.Testing` | `GateOf` of the bundle's or the fixture's dialect |
| | `QueryTyperTests`, `MappedTypeNamesTests`, `SqlFileReaderTests` | `Off` |
| `SqlFileParser.Parse` | `SqlFileReader.Read` | its own |
| | `Sidecars` of `tests/SqlSource.Testing` | `GateOf` of the run's dialect |
| | `UserDocsSamplesTests` | `GateOf` of the sample's dialect: nothing today, and in phase 6 a `sql mysql` sample's type-override marker is then read by the family's rules while the switch still exists |
| | its eleven other test files, `ParseOf` among them | `Off` |
| `Parser`'s constructor | `Parse`; `PlanTemplating` | its own; `UnreleasedEngines.Off`, written out, so the templater's corpus does not change |

A caller that reads a file a gate already let through passes `GateOf`, so 1-1b changes none of them.

- `SqlMarkerScope.Engine` is `EngineOf(rules.Dialect, unreleased)`.
- **`ParsedSqlFile` gains `DatabaseEngine? Engine`**, `DescribingEngineOf` of the dialect the file was read by.  `SidecarChecker.CanCheckQueries` reports `SQLSRC209` when it is null, and `HasTypeMap` asks the same; `MethodPlanner` passes over such a file; `QueryTyper.Type` and `TypeModels` read it; `UsesEntriesOf` compares it with the loop's engine.  None of them calls `SqlDescribableDialects` again.
- Why: one pipeline input, where the dialect is already resolved, not a value combined into four steps.  `Engine` is null exactly where `Contains` is false today, and those callers used the fallback only for a file with no usable entry.

### Gate two: the tool's plan

`SqlSourceWriteManifest` writes `SqlSourceUnreleasedEngines=true` after `SqlSourceBuildFolders=`, only when the property is `true`: otherwise a manifest is byte for byte today's, and the format stays version 2.  `ProjectManifest` gains `Unreleased`, `ClaimedFile` carries its project's, and `RunPlanner.Parse` hands it to the two readers, so the first project that claims a file decides.  `PlanQuery` tests `parsed.Engine is null`.

Past the plan the tool asks `OwnEngineOf`, since a dialect that reached a database or a bundle passed a gate: `BundleReplay.Plan` and `BundleDescribers.For` give `SQLSRC291` when it is null, and `DiagnoseRun.RenameAndWriteAsync` switches on it.  `SampleSql.Build` builds a dialect with no engine as PostgreSQL's, `OwnEngineOf(dialect) ?? DatabaseEngine.PostgreSql`, so its text for every dialect is exactly today's: 0-4a's tests call it with `mysql`.  If 0-4b has not merged, `ReplayLines.IsDecision` takes its prefixes from `DialectOf` of each of `DatabaseEngines.All`.

The gate for a bundle with no project needs an engine to refuse, and is 1-1c's.

### `DarkEngines`

`tests/SqlSource.Repository/DarkEngines.cs`, public, holds text, since that project references nothing.

It has `All`, a `DarkEngine(Dialect, DisplayName, SiteFolder)` for `mysql` and for `mariadb`; `Diagnostics`, a list of ids, empty until a unit adds one; and `HoldsDialect`, `HoldsDiagnostic` and `HoldsSiteFolder`.

It lists the two engines now, before their members exist, and no test consults it in this unit: 1-1b ties it to `UnreleasedEngines.Holds`, 1-1c to the documentation tests, and 1-3b reads it for the images.

### The record of today

`QueryMethodCorpus` gains a list of two cases outside the engines' rows, `unreleased-off/mysql` and `unreleased-off/mariadb`, which `QueryMethodCorpusTests` runs and counts as cases, with golden files under `Golden/unreleased-off/`.  Each is one run with no property:

- four types, one for each output, each claiming a file of two queries under the dialect;
- in the `sql` file's header, `-- type-override: int4=long` and `text[]=string[]`, keys only PostgreSQL reads;
- in the `methods` file, a query with a parameter written in two spellings, and one with a list parameter under `NOT` inside an aggregate: what 0-3's rules of parameters decide, which the parser reads for every file;
- beside the `models` file, a sidecar written by hand (`Sidecars.HandEdited`) with one entry of its first query: `engine` the dialect's name, no `describerRevision`, `toolVersion` `0.1.0`, and type objects that hold `name` alone;
- a fifth file, read as `postgres` by its header marker, at `models`, whose sidecar's one entry has the dark engine's name.

The sidecars are what 1-1b and 1-2 could change with the switch off, a revision for the name and a record with required keys; the parameters are what 3-2 could.  **The unit's first commit adds the cases and their files and nothing under `src/`**, so they hold the output of the commit before.  No later commit of this unit, of 1-1b or of 1-2 changes them.

### Release notes

`.github/workflows/publish.yml` creates a release with `--generate-notes`, and the repository has no `.github/release.yml`, so a release cut during the epic would list its pull requests' titles.  This unit adds `.github/release.yml`, whose `changelog.exclude.labels` holds `unreleased-engines`, and creates that label.  Labels are read when a release's notes are generated, so one added late still works.

The outline's step 10 asks every pull request of the epic for the label, but the manager builds a child's brief from the repository's rules.  So root `AGENTS.md`, "Pull requests", gains a third rule, about 290 bytes of the 1,811 the file has free today, which needs neither 0-7a nor its room:

> 3. **Label every pull request of the MySQL and MariaDB epic `unreleased-engines`.**  `.github/release.yml` leaves a pull request with that label out of a release's generated notes, so that no release names an engine a user cannot use.

The rule and the file's entry stay until the launch release is published, so that its generated notes leave the epic's pull requests out; the owner removes both after that release, as 6-5's brief says.

## Tests

- **Nothing changes**: no file under `tests/SqlSource.Tests/Generator/Golden/`, the two new cases after their first commit included, under `tests/SqlSource.Tool.Tests/Fixtures/`, in the templater's corpus, or in any sidecar.
- An existing test changes only where it passes the new argument or lists the props' properties or the manifest's lines.  `All_Dialects_ArePostgresAndSqlServer` keeps its name and holds `All(off)`.
- `UnreleasedEngines.Of`: `true` in any case is on; null, empty and `1` are off.  `SqlDescribableDialectsTests`: every member for every dialect under both values, which agree; `OwnEngineOf` inverts `DialectOf`.  `SampleSql.Build` gives a `mysql` query PostgreSQL's text.
- **The value travels.**  A run with the property gives a `FileParseInput` whose `Unreleased` is on, and equals the run without it for files of every dialect, `mysql` included.  A caching test holds the provider across an edit to a `.sql` file.
- `ManifestTargetTests`: the line with the property, no line without; `ManifestReader` reads it; a `ClaimedFile` carries its manifest's value.  `GeneratorParityTests` gains a case with the switch on.
- **Pins for 1-1b**, which pass on today's code and must not change: `RunPlanner` gives a `mysql` file `NotDescribable` and `SQLSRC209`; `RunDecisions`, on a `postgres` file whose sidecar holds an entry named `mysql` at revision 2 with the query's hash, reports no `SQLSRC221` and describes the query again; `BundleReplay.Prepare` refuses a bundle of engine `mysql` with `SQLSRC291`.
- `DarkEngines`: its three questions, for a held and an unheld text.
- **Only in 1-1b**: `All(on)` naming four, a `mysql` file past the gate, and `DarkEngines` against `Holds`.  **Only in 1-1c**: the bundle gate and what reads `DarkEngines`.  The test above that on equals off for a `mysql` file is narrowed there to the released dialects.
- `tools/check-package.sh` passes unchanged.

## Documents

- `docs/architecture/generator.md`: the pipeline (the provider, `ParsedSqlFile.Engine`), "How the dialect reaches the parse", "The tool runs the same code", where the planner no longer calls `Contains`.  Each says that phase 6 removes the switch.
- `docs/architecture/msbuild-and-manifest.md`: the property and the line.  `docs/architecture/tool.md`: the plan's gate.
- `src/SqlSource/AGENTS.md` (five properties), `src/SqlSource/Parsing/AGENTS.md`, `tests/README.md` (the two cases, `DarkEngines`), the comment of `TestOptionsProvider`.
- `.github/workflows/README.md`, at `publish.yml`: the notes leave out the label.  Root `AGENTS.md`: the rule above.
- The outline's units table.  Nothing under `site/`, `examples/` or the readmes.

## Out of scope

- The members, every engine switch and the stubbed arms: 1-1b.  The bundle gate and its environment variable, the documentation tests' use of `DarkEngines`, the revision guard: 1-1c.
- Turning the property on in a project: 1-3b.

## Left to the plan

The tracking name; the name of the corpus's list; the queries of the comparison's files; the comment in `SqlSource.props`.

## Risks and checks first

- The unit's proof is that nothing changes, so a mistake in a gate shows only in 1-1b.  The pins above are there for that.
- Read what 0-2 and 0-4a merged first: how `All` is built, `HasTypeMap`, and the parse results' members.
- Count `Parse`'s callers again before planning: the table's count is of commit `4f58251a`.
- `Sidecars.HandEdited` must be able to write an entry with no `describerRevision` and a type of one key; if it cannot, the case writes the sidecar's text itself.
