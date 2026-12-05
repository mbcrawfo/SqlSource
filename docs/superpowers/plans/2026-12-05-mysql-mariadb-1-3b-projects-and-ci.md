# 1-3b: the two database-test projects and their CI legs — implementation plan

> **For agentic workers:** the spec is [the 1-3b design](../specs/2026-12-03-mysql-mariadb-1-3b-projects-and-ci-design.md).  Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `tests/DatabaseTests/MySql` and `tests/DatabaseTests/MariaDb` exist, start their server through the harness of 1-3a, hold it to its image, compile the shared sources of `tests/DatabaseTests/MySqlFamily/`, build with the dark switch on, and run in a CI leg each on the default and floor image, with MariaDB's in-between images at night.

**Architecture:** two test projects shaped as `Postgres.csproj`, each with its fixture (a sealed subclass of the harness's `MySqlContainer` or `MariaDbContainer`), its collection and two global aliases, `FamilyDatabases` and `UsesFamily`, through which the linked files of `MySqlFamily/` name the project's fixture and collection.  The switch is set by `tests/DatabaseTests/Directory.Build.props` on the projects whose names start `MySql` or `MariaDb`.

## What merged differs from the spec

- **`SupportedVersionsTests.ListedEngines`** already filters `!DarkEngines.HoldsDialect(engine)` and has no `AwaitingProjects`: 1-1c's filter merged before 1-3a, which dropped its own (outline, row of 1-3a).  Nothing to swap here; the facts pass over the family as they are.
- **The fixture's image row.**  The smoke test "holds the image to the variable or the default", which needs the engine's `EngineImage` row, and the harness keeps its own `Engine` member `private protected`.  Each fixture gains `internal static EngineImage Images`, beside `Dialect`, and passes `Images.Image` to its base, so the linked test reads the row through `FamilyDatabases` as the spec's rule asks.  An implementation choice: it changes no guarantee.

## Tasks

### Task 1: the projects and the shared smoke test

**Files:** create `tests/DatabaseTests/{MySql,MariaDb}/{MySql,MariaDb}.csproj`, `{MySql,MariaDb}Databases.cs`, `Uses{MySql,MariaDb}.cs`, `FamilyAliases.cs`, `RunningProjectTests.cs`, `packages.lock.json`; `tests/DatabaseTests/MySqlFamily/FamilyDatabasesTests.cs`, `MySqlFamily/AGENTS.md`.  Modify `SqlSource.slnx`, `Directory.Packages.props` (`MySqlConnector` 3.0.0), the five `InternalsVisibleTo` lists, `tests/DatabaseTests/Directory.Build.props` (the switch).

- [ ] Write `FamilyDatabasesTests` first: database `fixtures` and the server's version; `ImageProblems` empty; `MySqlFamilyVersion.Parse(connection.ServerVersion)` equals `Parse(VERSION())`; `Images.Image` is the variable's value or the default; `SkipBelow` at the server's major and minor passes and one minor above skips; `Dialect` is the engine's dialect, which a server's `IsMariaDb` decides.
- [ ] Add the projects, the fixtures, the collections, the aliases and the `RunningProjectTests` copies; restore with lock files; build both.
- [ ] Run both projects on the default and the floor image: `dotnet test --project tests/DatabaseTests/MySql`, and with `SQLSOURCE_TESTS_MYSQL_IMAGE=mysql:8.4.13.1`; MariaDB with `mariadb:10.11.20`, and the two in-between images.
- [ ] `dotnet msbuild -getProperty:SqlSourceUnreleasedEngines` gives `true` for the two projects and nothing for every other project of the folder.

### Task 2: scopes, CI and the repository's tests

**Files:** `tools/test-scopes.txt`, `.github/workflows/build.yml`, `.github/workflows/nightly.yml`, `.claude/skills/reviewing-test-quality/projects.txt`, `tests/SqlSource.Repository.Tests/{CiTestProjectsTests,TestLayoutTests}.cs`, `Validation/{TestScopesFileTests,PinnedImagesTests}.cs`.

- [ ] Tests first: thirteen projects (`TestProjects_Solution_AreTheThirteenTestProjects`); the two globs beside RoslynFloor's; `MySqlFamily_Files_AreSourceAndItsAgentsFileAlone`; a row of `Of_RealPath_IsDecidedAsIntended` per new line; the two READMEs in `Document_EveryPinnedTag_IsAnImageOfTheRegistry`.
- [ ] The scope lines of the spec, after SQL Server's block; the two `include` rows of `test-database`; the nightly job `test-mariadb`; the two lines of `projects.txt`.
- [ ] Run `tests/SqlSource.Repository.Tests`; check `StartingJobs_OfEachWorkflow_AreAtMostTen` counts 9 and 8; `./pre-commit-validation.sh --plan` on `MySqlDatabases.cs`, `MariaDbDatabases.cs` and `FamilyDatabasesTests.cs`.

### Task 3: documents

- [ ] New `tests/DatabaseTests/MySql/README.md` and `MariaDb/README.md` (running, "The images").
- [ ] `tests/DatabaseTests/README.md`, `tests/README.md`, `CONTRIBUTING.md`, `tools/README.md`, `.github/workflows/README.md`, the workflows' head comments, `tools/pull-test-images.sh`'s head comment.
- [ ] `AGENTS.md`: root rule 5, `tests/AGENTS.md`, `tests/DatabaseTests/AGENTS.md`, `.github/AGENTS.md`, new `MySqlFamily/AGENTS.md`; `AgentsFileTests` holds the sizes.
- [ ] The outline's row of 1-3b: `done`, with what merged differs.

### Task 4: the numbers

- [ ] The local cost: `./pre-commit-validation.sh` on a change to a shared file, with the family's projects and without them, and each new container's start and memory (`docker stats`).
- [ ] After the PR's runs: `ci_times` over the last ten green runs of `main` and at least five of the pull request, and each family leg's build, pull and container start on both images.
