# 1-3a, the harness of the family's database tests: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** the harness can start a MySQL or a MariaDB server from a pinned image and say whether the server is the one the image's tag names; no project uses it yet.

**Architecture:** six registry lines and two `EngineImage` rows; an abstract `MySqlFamilyContainer` with the two engines' subclasses `MySqlContainer` and `MariaDbContainer`; a pure `MySqlFamilyVersion` that parses the server's text and lists what is wrong with an image, tested with no server.

**Tech stack:** .NET 10, xunit v3, Shouldly, Testcontainers 4.17.0 (`MySql`, `MariaDb`, and `MsSql`, `PostgreSql` moved to it).

**Spec:** [`docs/superpowers/specs/2026-12-03-mysql-mariadb-1-3a-harness-design.md`](../specs/2026-12-03-mysql-mariadb-1-3a-harness-design.md).

## Where the merged code differs from the spec

- 0-7a's `EngineImage` row takes no parser, so neither family row gives one.
- `PinnedImagesTests` already walks the declared engines for every scope and workflow fact (`DeclaredEngine_OfTheScopes_HasItsImages`, `BuildWorkflow_…`, `NightlyWorkflow_…`); its one registry walk, `Repository_EveryEngine_HasAForm`, is the form, which this unit adds.  Nothing in it changes.
- 1-1c merged first and filters `SupportedVersionsTests.ListedEngines` by `DarkEngines`, which leaves out the same two engines, so this unit's `AwaitingProjects` was dropped at the sync and 1-3b has no list to replace.
- `tools/pull-test-images.sh` pulls only declared engines, so local validation pulls no family image before 1-3b.
- A restore writes eleven lock files, and with them each file's stale project versions (`0.2.1-dev` and `0.1.0-dev` to `0.3.0-dev`), as any restore of them does.  `tests/SqlSource.Repository.Tests` and `RoslynFloor`, whose lock files a forced restore rewrote for that alone, are left as they are.

## Global constraints

- Pins: `mysql:9.7.4.1` default `9.7.4`; `mysql:8.4.13.1` floor `8.4.13`; `mariadb:12.3.4` default `12.3.4-MariaDB-ubu2404`; `mariadb:10.11.20` floor `10.11.20-MariaDB-ubu2204`; between `mariadb:11.4.14` `11.4.14-MariaDB-ubu2404` and `mariadb:11.8.10` `11.8.10-MariaDB-ubu2404` (findings, "The pins").
- Testcontainers 4.17.0 for all four modules; no `MySqlConnector` in the harness.
- No file under `src/`, `site/`, `examples/`, no golden file, fixture or sidecar changes.
- 1-1a has merged, so the pull request carries the label `unreleased-engines`.

## Review focus

1. A MariaDB floor's handshake text, `5.5.5-10.11.20-MariaDB-ubu2204`: `Parse` drops the prefix only when a digit follows it (`Parse_HandshakeText_DropsThePrefix`, and `5.5.5-x` read as 5.5.5).
2. A four-part MySQL tag whose hotfix the server never shows: `OfTag` ignores the fourth number, and the registry line is the only place it is held.
3. A server text with no version: `Parse` throws `FormatException`, and `ProblemsOf` reports it as a line, never throws.
4. A tag of neither form (`mysql:9.7`, `mariadb:latest`): one line for the tag, no throw from `OfTag`.
5. `SkipBelow` across a minor within a major (11.4 against 11.8).

---

### Task 1: Packages

**Files:** `Directory.Packages.props`, `tests/DatabaseTests/TestHarness/TestHarness.csproj`, the eleven lock files, `tests/SqlSource.Repository.Tests/TestLayoutTests.cs`.

- [ ] Test `TestcontainersModules_OfThePackagePins_ShareOneVersion`: every `PackageVersion` of `Directory.Packages.props` whose `Include` starts `Testcontainers.` has one `Version`, and there are at least two.  `TestHarness_References_BringNoDriverAndNothingOfTheTool` lists `Testcontainers.MariaDb` and `Testcontainers.MySql`.
- [ ] Pin `Testcontainers.MariaDb`, `.MySql` at 4.17.0 and move `.MsSql`, `.PostgreSql` to it; reference both from the harness; `dotnet restore`.

### Task 2: `MySqlFamilyVersion`

**Files:** create `tests/DatabaseTests/TestHarness/MySqlFamilyVersion.cs`, `tests/SqlSource.Tests/TestHarness/MySqlFamilyVersionTests.cs`.

**Produces:** `internal readonly record struct MySqlFamilyVersion(int Major, int Minor, int Patch, bool IsMariaDb)` with `Parse(string)`, `OfTag(string image)`, `ProblemsOf(EngineImage, string image, string serverText, string pinnedTag, bool servesMariaDb) : IReadOnlyList<string>`, `IsBelow(int major, int minor) : bool`, and constants `MySqlTag = @"^\d+\.\d+\.\d+(\.\d+)?$"`, `MariaDbTag = @"^\d+\.\d+\.\d+$"`.

- [ ] Tests: `Parse` of the six `VERSION()` texts and of `5.5.5-10.11.20-MariaDB-ubu2204`; `Parse("beta")` throws; `OfTag` of `mysql:9.7.4.1` and `mariadb:12.3.4`; `ProblemsOf`, one fact per line (tag form, no registry version, text not the registry's, a part differs, MariaDB or not) and one with none; per family registry line: `Parse(version) == OfTag(image)`, tag matches the engine's form, `IsMariaDb` is the engine's; `IsBelow` within and across a major.
- [ ] Implement; `ProblemsOf` compares parts only when both sides parse.

### Task 3: registry, `EngineImage` rows and the containers

**Files:** `pinned-images.txt` (six lines, head comment), `EngineImage.cs` (`MySql`, `MariaDb` in `All`), `EndToEndEngine.cs` (`MySql`, `MariaDb`: folder `tests/DatabaseTests/<MySql|MariaDb>/EndToEnd`, script whole), create `MySqlFamilyContainer.cs`, `MySqlContainer.cs`, `MariaDbContainer.cs`; `TestDatabases.cs` comment; `PinnedForms.cs`; `EngineImageTests.cs`, `PinnedImagesTests.cs` (forms).

**Produces:** `public abstract class MySqlFamilyContainer(DbProviderFactory factory, string image) : IAsyncLifetime` with `Version`, `Major`, `Minor`, `ConnectionString`, `ConnectionStringOf`, `SourceOf`, `ExecuteAsync`, `ScalarAsync`, `ImageProblems`, `SkipBelow(int major, int minor, string reason)`, `SkipUnlessRecordedMajor(string)`, protected `DatabasesOf(int major, int minor)`, virtual `PrepareImageAsync`, `BuiltAsync`; `private protected abstract` `Engine`, `Files`, `PinnedTag`, `ServesMariaDb`, `Build(string image) : IDatabaseContainer`.  `MySqlContainer` builds `MySqlBuilder(image)` as `root` with `--log-bin-trust-function-creators=1`; `MariaDbContainer` `MariaDbBuilder(image)` as `root`.

- [ ] `EngineImageTests`: the two rows in each fact (`[8, 9]`, `[10, 12]`, `Once`, `VersionOf` of a family image); `PinnedImagesTests.IsPinned_…` gains `mysql:9.7.4.1`, `mysql:9.7.4`, `mysql:9.7` (no), `mariadb:12.3.4`, `mariadb:12.3.4.1` (no), `mariadb:12.3` (no).
- [ ] Implement; build.

### Task 4: measure, document, validate

- [ ] A scratch program in the session's scratchpad, never committed, subclasses both containers with `MySqlConnector` 3.0.0 and runs the spec's five measurements on the six images; its output goes in the findings' new section "The harness (1-3a)".
- [ ] `tests/DatabaseTests/README.md` "The harness", `tests/README.md` harness row, root `AGENTS.md` rule 5 bullet, `TestHarness.csproj` comments, the outline's row of 1-3a.
- [ ] `./format.sh`, `./pre-commit-validation.sh --full`, commit.
