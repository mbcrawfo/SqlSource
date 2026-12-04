# 1-1c - The dark guards

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 1.  **Needs:** 1-1b.  **Needed by:** 1-4.  **Closes:** nothing.

## Goal

Three guards hold the dark period from the moment a describer of the family exists: a bundle with no project is replayed only when the environment says so, the tests that tie the manual to the code pass over what `DarkEngines` holds, and the describer-revision guard keeps a held engine at revision 1 without asking for a decision.

**Nothing before 1-4 needs them.**  No unit before 1-4 registers a describer, so `BundleDescribers.For` gives a family bundle `SQLSRC291` whatever the environment.  None adds a diagnostic for the family, so `DarkEngines.Diagnostics` is empty, and none adds a fixtures folder.  1-4 does all three, and so waits for this unit.

## Today

As 1-1b leaves it.

- **A bundle with no project.**  `replay` and `diagnose --scrub` go through `BundleReplay.Prepare(bundle, path, describers, token)`: `CaptureOf`, `EngineOf`, `Plan`, `BundleDescribers.For`, `ExpectedOf`.  `Plan` asks `OwnEngineOf`, which since 1-1b gives a `mysql` bundle an engine; `For` then finds no describer.  `RenamingProof` and `ExpectedFile` call `Plan` themselves, on a bundle `diagnose --query` wrote.  The environment comes through `ToolHost.GetEnvironmentVariable`.
- **`CliReferenceTests`** asks `site/reference/cli.md` for a row for every option that is not hidden, and for every `"SQLSOURCE_..."` literal of the files under `src/SqlSource.Tool/`.
- **`DarkEngines`** (`tests/SqlSource.Repository/`, 1-1a) holds the two engines' dialect, display name and site folder, and a list of diagnostic ids, empty.  One test holds it to `UnreleasedEngines.Holds` (1-1b); nothing else reads it.
- **`DiagnosticsDocumentTests`** builds `Descriptors` from `SqlDiagnostics.All` and `ToolDiagnostics.All` and holds the sections of `site/diagnostics.md` and the links of the table of `site/reference/errors.md` equal to it, in order.
- **`SiteStructureTests`** reads `DatabaseNames()`, the folders of `site/reference/databases/`, and `DatabaseDialects()`, the rows of the support table.  It wants a tab for each folder in every tab group that names a database, a row for each folder, and five pages in each folder.
- **`SupportedVersionsTests`** names PostgreSQL and SQL Server in each test; 0-6 and 0-7a may have made some walk the registry or a workflow.
- **`DescriberRevisionGuardTests`** runs over `Engines`, `All(off)` since 1-1a: an engine has a revision and a `revision.json`; its `revision` is `DescriberRevisions.Of`'s, asked with `unreleased` false since 1-1b; its cases are the fixture cases; each case has the fingerprint of its `expected.json`, and a reason.  A `revision.json` is written by hand.

## Design

### Gate three: a bundle with no project

- `UnreleasedEngines` gains `public const string EnvironmentVariable = "SQLSOURCE_UNRELEASED_ENGINES";`.  The constant is in the generator's project, with the type, so `CliReferenceTests`, which reads the tool's files, does not ask the manual for a row.  Rejected: a hidden option of the two commands, which every script and test that replays a family bundle would have to pass, where one variable serves a whole job.
- `BundleReplay.Prepare` gains a required parameter, `UnreleasedEngines unreleased`, before the token.  After `EngineOf` and before `Plan` it returns `BundleErrors.NoDescriber(path, engine)`, `SQLSRC291`, when the bundle's engine names a dialect whose `GateOf` is on and `unreleased` is off.  That is the error such a bundle gets today.
- Its two callers, `ReplayCommand` and `DiagnoseRun.ScrubAsync`, pass `UnreleasedEngines.Of(host.GetEnvironmentVariable(UnreleasedEngines.EnvironmentVariable))`.  A test that calls `Prepare` passes the value it is about.
- `Plan` stays ungated: `RenamingProof` and `ExpectedFile` reach it only for a bundle of a query that a project's plan let through.
- A run with a project never reads the variable: its manifest decides (1-1a).

### The documentation tests read `DarkEngines`

- **`DiagnosticsDocumentTests`.**  `Descriptors` leaves out each descriptor whose id `DarkEngines.HoldsDiagnostic`, so the order of sections, each section's title and reporter, and the table of `errors.md` do not ask for it.  A new test, `DarkDiagnostics_OfTheList_AreDescriptorsWithNoSectionAndNoLink`, fails when a held id is no descriptor's, when `site/diagnostics.md` has a section for it, or when `errors.md` links it.  So the exemption cannot hide a diagnostic that is documented, and a stale id fails.
- **`SiteStructureTests`.**  A folder that `DarkEngines.HoldsSiteFolder` is left out of the folders a tab group must cover and of the folders the support table must have a row for.  The five-pages test keeps every folder: a folder that exists is whole.  The filter is one private method over the list of names, tested with made-up names, since the site has no such folder before phase 6.
- **`SupportedVersionsTests`.**  A test that walks the engines or the images of 0-7a's registry, or of a workflow, passes over an engine `DarkEngines.HoldsDialect`.  If every test there still names its engine when this unit starts, none changes, and 1-3b's images are simply not asked about.
- None of the three reads `UnreleasedEngines`: `tests/SqlSource.Repository` references nothing, and 1-1b's test holds the two lists equal.

### Describer revisions while dark

`DescriberRevisionGuardTests.Engines` becomes `All(on)`.  For an engine `DarkEngines.HoldsDialect`:

- nothing is asked until `Fixtures/Describers/<engine>/` exists, which 1-4 makes;
- then `Guard_Engine_HasARevisionAndARevisionJson`, `Guard_Revision_IsTheEnginesRevision` and `Guard_Cases_AreTheFixtureCases` hold as for any engine, with `Of` asked with `unreleased` true;
- a new theory holds its revision at 1;
- `Guard_Case_HasTheFingerprintOfItsExpectedJson` holds, and its message for a held engine says to write the new fingerprint and to raise nothing;
- `Guard_Case_HasAReason` is not asked: a case of a held engine keeps the text `recorded while dark`, and the rule that a new fingerprint never keeps an old reason does not apply.

For a released engine every theory is as today.  6-5 ends the exemption, and the engines launch at revision 1.

## Tests

- **The gate**: `Prepare`, on a host whose registry has a describer for `mysql`, refuses a `mysql` bundle with `SQLSRC291` when the value is off and reaches the describer when it is on; a `postgres` bundle is prepared under both.  `ReplayCommand` and `ScrubAsync` each read the variable through the host: unset, `true`, and any other text.  1-1a's pin that a `mysql` bundle is refused keeps its assertion.
- **The diagnostics**: with a made-up held id, the new test's three failures; with the real list, empty, every existing test passes unchanged.
- **The site**: the filter on made-up folder names; every existing test passes unchanged.
- **The guard**: for a held engine with no folder, no row; the fingerprint's message for a held engine; the new theory.  The cases of a held engine with a folder are 1-4's to show, with its first fixtures.
- No file changes under `tests/SqlSource.Tests/Generator/Golden/` or `tests/SqlSource.Tool.Tests/Fixtures/`, and `site/` is not touched.
- **Only in 1-1b**: `DarkEngines` against `Holds`.  **Only in 1-4**: a held diagnostic left out of the real document, and a real `revision.json` of a held engine.

## Documents

- `docs/architecture/tool.md`: the bundle gate and its variable, saying that phase 6 removes it.
- `docs/architecture/sidecar-format.md`, "The guard": what is asked of a held engine.
- `tests/README.md`: which tests consult `DarkEngines`, and that a unit that adds a diagnostic for the family adds its id there.
- The outline's units table.  Nothing under `site/`, and `site/reference/cli.md` in particular gains no row.

## Out of scope

- Registering the family's describers, the first held diagnostic and the first fixtures: 1-4.
- The gates of the parse and of the plan: 1-1a.  The members and every switch: 1-1b.
- The images' rows of the support table: 6-4.

## Left to the plan

The filter's name in `SiteStructureTests`; the new theory's name; where the two commands read the variable.

## Risks and checks first

- If `CliReferenceTests` has come to read the generator's files, the variable is exempted there by a list in `DarkEngines`, and this spec's reason for the constant's place no longer holds.
- Read what 0-6 and 0-7a made of `SupportedVersionsTests` before planning: only then is it known whether a test there walks engines.
- If 1-2 has merged, `FixtureFingerprint` reads a family type whole; if not, nothing here depends on it.
