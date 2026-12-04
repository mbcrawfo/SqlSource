# Validation scopes for any set of engines Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `tools/test-scopes.txt` declares its engines and a path's scope is `none`, `all` or a list of them; `TestScopes`, `pre-commit-validation.sh` and the three recording and pulling scripts hold no engine's name, so 1-3b adds `mysql` and `mariadb` by editing the file alone.

**Architecture:** The file gains `engine` lines; `TestScope` becomes a value type of names; the C# reader and the bash reader each go through the file once.  The script keeps one verdict per declared engine in computed variables (`engine_<name>_*`), as bash 3.2 allows.  The scripts that took "both engines" loop over a list of their own.

**Tech Stack:** C# (.NET 10, xunit.v3, Shouldly), bash 3.2.

**Spec:** [`docs/superpowers/specs/2026-12-03-mysql-mariadb-0-5-validation-scopes-design.md`](../specs/2026-12-03-mysql-mariadb-0-5-validation-scopes-design.md)

**Execution:** native, in the unit's own session.  The tasks share one type (`TestScope`) that every test and the script's output words depend on, so each task needs the previous one's names; a subagent per task would re-read the same five files each time.

## Checked against the code (2026-12-04, `9ba738ef`)

- The spec's file list, the four `TestScope` callers (`RepositoryRoot.Refuse`, `ProjectIncludes.Refused`, the four `RunningProjectTests`) and the scripts are as the spec describes.
- Callers of every newly narrowed file were searched again with `git grep -w` on each type the file declares.  New hits since `4f58251a` are comments (`QueryMethod.cs`, `SqlDiagnostics.cs`, `DefaultImages.cs`, each `*BundleLeaks.cs` naming the other), the member `TypeKeyNames.SqlServerNames` (not the class `SqlServerNames`), `ModelReader` matching on `PostgresType`, and `PostgisContainerTests` in `SqlSource.Tests`, which always runs.  No line is left out.

## Global Constraints

- The grammar's name: a lower-case letter, then lower-case letters and digits; refused names `none`, `all`, `both`, `engine`, `project`.
- A path no line matches is `all`; `all` includes engines declared later.
- `Parse` puts a list in the `engine` lines' order; `b,a` equals `a,b`.
- `pre-commit-validation.sh` stays bash 3.2: no associative arrays; empty arrays as `${a[@]+"${a[@]}"}`.
- No file under `src/` changes; no golden file, fixture or sidecar changes.
- Shouldly's `ShouldContain` on strings ignores case: a message that must hold `none` and not `None` asserts with `Case.Sensitive`.

## Review Focus

1. A scopes file with no `engine` line: `pre-commit-validation.sh` stops naming the file (Task 3, checked by `--plan` by hand on a copy).
2. A list scope that names an engine declared *below* it: refused with the line number (Task 1 theory row).
3. A path whose scope is `a,b` against a project of `c`: `RepositoryRoot` throws with `a,b` in the message (Task 2).
4. `describe-end-to-end.sh postgres postgres` or an unknown engine: once each / usage and exit 2 before any container (Task 5, by hand).
5. `pull-test-images.sh mysql`: usage and exit 2 before a pull, since `mysql` is not declared (Task 5, by hand).

---

### Task 1: `TestScope` and the grammar

**Files:**
- Create: `tests/SqlSource.Repository/TestScope.cs`
- Modify: `tests/SqlSource.Repository/TestScopes.cs`
- Test: `tests/SqlSource.Repository.Tests/Validation/TestScopesTests.cs`

**Interfaces:**
- Produces: `readonly struct TestScope : IEquatable<TestScope>` with `None`, `All`, `For(params string[])`, `IsAll`, `Engines`, `Includes(string)`, `ToString()` (`none`, `all`, `a,b`), `==`/`!=`.  `TestScopes.Engines : IReadOnlyList<string>`; `TestScopes.Projects : IReadOnlyDictionary<string, string>` (assembly name to engine); `Of` returns `TestScope.All` for no match; `Runs(project, scope) => !Projects.TryGetValue(project, out var e) || scope.Includes(e)`.

- [ ] Rewrite `TestScopesTests` on the spec's three-engine text (`alpha`, `beta`, `gamma`): `Engines` in order; first match wins; no match is `All`; `shared/ab/x` includes `alpha`,`beta` not `gamma` and prints `alpha,beta`; `beta,alpha shared/ab/*` parses equal; `Runs` for each project against `None`, own engine, list with/without, `All`, and an unlisted project.  Keep the matching, comment and refused-character tests.
- [ ] Theory `Parse_RefusedLine_ThrowsNamingTheLine(string line)`, each row put as line 4 after three `engine` lines, asserting `line 4`: `engine`, `engine a b`, `engine Alpha`, `engine 1a`, `engine a-b`, `engine none`, `engine all`, `engine both`, `engine engine`, `engine project`, `engine alpha` (twice), `project alpha`, `project delta tests/X/X.csproj`, `project alpha tests/X/X.csproj extra`, a project listed twice, `alpha`, `alpha a/* b`, `alpha,,beta a/*`, `alpha, a/*`, `delta a/*`, `alpha,alpha a/*`, `alpha,none a/*`, `all,alpha a/*`, and a name used above its `engine` line.  Fact: `both a/*` throws with `all` in the message.
- [ ] Run `dotnet test --project tests/SqlSource.Repository.Tests -- --filter-class *TestScopesTests`: fails to compile.
- [ ] Implement `TestScope` (holds a `string[]`; `None` is `default`; `All` a flag) and the parser.  Messages keep the form `Test scopes line {n}: …`.
- [ ] Run it: passes.

### Task 2: Callers and the other validation tests

**Files:**
- Modify: `tests/SqlSource.Repository.Tests/Validation/{RepositoryRootTests,ProjectIncludesTests,ContainerProjectInputsTests,TestScopesFileTests}.cs`, `tests/SqlSource.Repository.Tests/CiTestProjectsTests.cs`
- Create: `tests/SqlSource.Repository.Tests/SolutionProjects.cs`, `tests/SqlSource.Repository.Tests/Validation/ValidationScriptTests.cs`
- Modify: `tools/test-scopes.txt` (engine lines, the spec's `+` lines, header)

- [ ] `RepositoryRootTests`: texts gain `engine postgres`/`engine sqlserver`; assert `sqlserver` with `Case.Sensitive`; new case: three engines, a path scoped `a,b`, passes for a project of `a` and of `b`, throws for `c`'s with `a,b` in the message.
- [ ] `ProjectIncludesTests`, `ContainerProjectInputsTests`: `is None` → `is none`; the helper prepends `engine postgres`.
- [ ] `SolutionProjects.TestProjects()` (moved from `CiTestProjectsTests`): folders of the solution's `tests/` projects that reference `xunit.v3`.  `CiTestProjectsTests` calls it.
- [ ] `TestScopesFileTests`: `Of_RealPath_IsDecidedAsIntended` takes the file's words, plus a row per `+` line and `all` rows for `DefaultImages.cs`, `LibraryRows.cs`, `ParameterBinder.cs`; replace the four-projects test with `ProjectFiles` equal to the `tests/DatabaseTests/` test projects whose own `.csproj`'s scope is not `none`; new: every declared engine has a project, and every project file's own scope runs it; new: every list line's pattern is `<folder>/*` with no other `*`, or holds no `*`.
- [ ] `ValidationScriptTests`: for each declared engine, no non-comment line of `pre-commit-validation.sh` holds the name with no letter, digit or `/` on either side; plus a fact that the regex finds `mysql_trigger` and not `a/mysql/b`.
- [ ] Edit `tools/test-scopes.txt` as the spec's listing shows, with a header that states the grammar and the narrow-line rule.
- [ ] Run `dotnet test --project tests/SqlSource.Repository.Tests`: all pass except `ValidationScriptTests` (the script still names both engines).

### Task 3: `pre-commit-validation.sh`

**Files:** Modify `pre-commit-validation.sh`.

- [ ] Read loop: `engine` arm fills `engines`; none declared stops with a message naming `$SCOPES`.  `scope_of` falls to `all`; the scopes file itself is `all`.
- [ ] Triggers: loop over `engines`, `first "engine_${engine}_trigger"` when `$scope == all` or `,$scope,` holds `,$engine,`; one `decide "engine_$engine"` each.  Initialise each trigger with `printf -v`.
- [ ] Filter: solution when every engine's `go` is true; the unread branch re-decides each engine; project loop uses `decision="engine_${project_engines[index]}"`.
- [ ] One `step "$engine tests" "engine_$engine"` per engine, in the file's order.  Head comment updated.
- [ ] Run `ValidationScriptTests`: passes.  Run `/bin/bash ./pre-commit-validation.sh --plan <path>` for one path of each `+` line, for `docs/x.md` and for `tools/test-scopes.txt`: the verdicts the spec shows.  Run shellcheck and shfmt.

### Task 4: The three scripts

**Files:** Modify `tools/pull-test-images.sh`, `tools/record-fixtures.sh`, `tools/describe-end-to-end.sh`.

- [ ] `pull-test-images.sh [engine ...] [image ...]`: reads `engine` lines of `tools/test-scopes.txt`; an argument with `:` or `/` is an image, any other must be declared, else usage and exit 2 before any pull; `default_image_of <engine>` maps `postgres`→`Postgres`, `sqlserver`→`SqlServer` constants and fails for an engine with no row.
- [ ] `record-fixtures.sh`: `ENGINES=(postgres mssql)`; usage built from it; no argument checks each with `engine_row` then records each.
- [ ] `describe-end-to-end.sh [engine ...]`: `ENGINES=(postgres mssql)`, `describe_sqlserver` → `describe_mssql`; arguments validated before anything starts; ends in a loop over the named engines in the list's order, once each, or all.
- [ ] Check by hand: usage errors exit 2; `pull-test-images.sh` with no argument pulls both defaults; `pull-test-images.sh postgres` pulls one; `record-fixtures.sh` with no argument and `describe-end-to-end.sh` with no argument leave no diff; `describe-end-to-end.sh postgres` starts no SQL Server container.

### Task 5: Documents

- [ ] `tools/README.md` ("Test scopes", "Pulling the test images", "Recording scripts"); `tools/AGENTS.md` (`ENGINES` in the `record-fixtures.sh` rule; the narrow-line rule); `src/SqlSource/AGENTS.md` and `tests/DatabaseTests/AGENTS.md` (a file scoped to one engine holds that engine's code alone; the latter: an engine's first project adds its `engine` line); `tests/README.md` ("Reading the repository") and `CONTRIBUTING.md` (an engine's projects, the scope words); "Writing the sidecars" of both engines' READMEs; `tests/Fixtures.props` comment; the outline's units table (0-5 `done`).
- [ ] `AgentsFileTests` and the documentation tests pass.
- [ ] `./format.sh`, then `./pre-commit-validation.sh --full`; commit.
