# 1-1c - The dark guards: implementation plan

Spec: [`2026-12-03-mysql-mariadb-1-1c-dark-guards-design.md`](../specs/2026-12-03-mysql-mariadb-1-1c-dark-guards-design.md).  Base: `main` at `97cd5d77` (1-1b merged).

**Goal:** a bundle of a held engine is replayed only when `SQLSOURCE_UNRELEASED_ENGINES` says so; the tests that tie the manual to the code pass over what `DarkEngines` holds; the describer-revision guard keeps a held engine at revision 1 without asking for a decision.

**Built inline**, test-first, one task at a time: each task is a few files, and the tasks share the test projects' build.

## Where the code differs from the spec

- `SupportedVersionsTests` already walks the registry: `ListedEngines => PinnedImages.Repository.Engines` (0-7a).  So it gains the `DarkEngines` filter now.  1-3a, open beside this unit, filters the same member by its own list (`AwaitingProjects`, the same two names) and expected 1-3b to swap it for `DarkEngines`; whichever of 1-1c and 1-3a syncs second keeps the `DarkEngines` filter and drops the other.
- `CliReferenceTests` still reads only `src/SqlSource.Tool/`, so the constant's place in the generator's project holds.
- 1-2 has not merged; nothing here depends on `FixtureFingerprint`.

## Choices the spec leaves to the plan

- **Where the commands read the variable**: at each caller, `UnreleasedEngines.Of(host.GetEnvironmentVariable(UnreleasedEngines.EnvironmentVariable))`, as the spec writes it.  No helper: two callers, one expression.
- **The filter of `SiteStructureTests`**: `ReleasedDatabases(IEnumerable<string> folders)`.  It filters both sides of the table-against-folders comparison, and the folders a tab group must cover, so that a held folder with or without its row passes.
- **The new theory**: `Guard_HeldEngine_IsAtRevisionOne`, over every engine `DarkEngines` holds, whether or not it has a folder, asking `DescriberRevisions.Of(engine, unreleased: true)`; with a `revision.json`, `Guard_Revision_IsTheEnginesRevision` ties the file to it.  Over held engines alone it would have no rows until 1-4, which xUnit fails.
- **The check of held diagnostics**: `HeldDiagnosticProblems(held, descriptors, sections, links)`, a pure function the new fact asks of the real list and a second test asks of made-up held ids against the real documents.

## Task 1: the bundle gate

Files: `src/SqlSource/Parsing/UnreleasedEngines.cs`, `src/SqlSource.Tool/Bundles/BundleReplay.cs`, `src/SqlSource.Tool/ReplayCommand.cs`, `src/SqlSource.Tool/Bundles/DiagnoseRun.cs`; tests `tests/SqlSource.Tool.Tests/Bundles/BundleReplayTests.cs`, `Commands/ReplayTests.cs`, `Commands/DiagnoseScrubTests.cs`, and the constant's test beside `UnreleasedEngines`' tests.

1. Tests first: `Prepare` with a registry holding `UnaskedDescriber(MySql)` refuses a `mysql` bundle with `SQLSRC291` when off and gives that describer when on; a `postgres` bundle is prepared under both; 1-1a's pin passes `Off`.  `replay` and `diagnose --scrub` of a `mysql` bundle with the variable unset, `true` and other text: `SQLSRC291`, past the gate (a malformed `expected.json`, `SQLSRC288`, for `replay`; a renamed bundle, `SQLSRC295`, for `--scrub`), `SQLSRC291`.  The constant's value.
2. `EnvironmentVariable` constant; `Prepare` takes `UnreleasedEngines unreleased` before the token and returns `BundleErrors.NoDescriber` after `EngineOf` when the engine's dialect is held and the switch is off; the two callers pass the host's variable.

## Task 2: the documentation tests read `DarkEngines`

Files: `tests/SqlSource.Repository.Tests/Diagnostics/DiagnosticsDocumentTests.cs`, `Documentation/SiteStructureTests.cs`, `Documentation/SupportedVersionsTests.cs`.

1. `Descriptors` leaves out held ids.  `DarkDiagnostics_OfTheList_AreDescriptorsWithNoSectionAndNoLink` asks `HeldDiagnosticProblems` of the real list; `HeldDiagnosticProblems_OfMadeUpIds_FindsEachProblem` gives a made-up id (no descriptor) and a documented one (a section and a link): three problems.
2. `ReleasedDatabases` and `ReleasedDatabases_OfMadeUpFolders_LeavesOutTheHeldOnes`; the tab-group test and the reading test use it.
3. `ListedEngines` passes over a held engine.

## Task 3: the revision guard while dark

File: `tests/SqlSource.Tool.Tests/Describing/DescriberRevisionGuardTests.cs`.

1. `Engines` from `All(on)`, through `AskedEngines(engines, hasFolder)`: a held engine is asked once its fixtures folder exists.  `Of` is asked with `unreleased` = held.  `Guard_HeldEngine_IsAtRevisionOne`.  `Guard_Case_HasAReason` over the cases of released engines.  The fingerprint's message from `FingerprintMessage(engine, name, actual)`, which for a held engine says to write the new fingerprint and raise nothing.
2. Tests: `AskedEngines` of made-up names; the message of a held engine and of a released one.

## Task 4: documents

`docs/architecture/tool.md` and `bundles.md` (the gate, its variable, phase 6 removes it), `docs/architecture/sidecar-format.md` "The guard", `tests/README.md` (which tests consult `DarkEngines`; a unit that adds a family diagnostic lists its id), the outline's units table.  Nothing under `site/`.

## Task 5: validate and review

`./format.sh`, `./pre-commit-validation.sh`, commit; `/branch-review:review --base origin/main` until clean.  No file under `Golden/` or `Fixtures/` changes.
