# Test cleanup phase 78: generator package mixed Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Apply the three findings of `tests/SqlSource.Tests/Package/BuildFileTests.cs`: delete two manifest tests whose claims a broader test of the same file makes, and strengthen the check that item metadata is never the argument of a property function, so that it sees metadata past a nested `$(...)`.

**Architecture:** Test changes only, and a limit added to the architecture page.  `src/SqlSource/build/SqlSource.targets:47` stays as it is, named as the rule's one exception (owner, p78 Q1).  No mutation scope runs these tests, so the guard is covers and run time.

**Tech Stack:** C#, xUnit v3, Shouldly, .NET regular expressions with balancing groups.

**Spec:** `docs/superpowers/specs/2026-11-13-test-cleanup-phase-78-generator-package-mixed-design.md`, under the epic `docs/superpowers/specs/2026-11-13-test-cleanup-epic-design.md` ("How a phase is done").

## Global Constraints

- Only the tests the findings name change.
- The epic's phase table: change only row 78.

Checked against the spec on `335a4e65`: every test the findings name is still there under its name and reads as the review wrote it.  Lines have moved, and the manifest target has gained a fourth item type since the review, `SqlSourceManifestUsingAlias`, which `Targets_ManifestTarget_MakesOnlyItemTypesThatStartWithSqlSource` lists and `Targets_ManifestTarget_WritesTheLinesOfVersion2InTheirOrder` pins by its line `@(SqlSourceManifestUsingAlias->'UsingAlias=%(Alias)=%(Identity)')`; so F-1-03 still holds, its exact set adding nothing the prefix rule and the ordered lines do not.  `SqlSource.targets:47` still holds `%(Identity)` as the second argument of `NormalizeDirectory`, and it is the only value of the build files the stronger check flags.  No document names a test this phase removes; the lines that name `BuildFileTests` (`docs/architecture/msbuild-and-manifest.md` and `src/SqlSource/build/AGENTS.md`) describe what stays, but the search section's "`BuildFileTests` forbids it", which now names the exception.

The branch was then rebuilt on `main` at `f49a0072` before the build was run again.  `main` changed no file of this phase, and its changes to `tests/SqlSource.Tests/TestHarness/` removed one test and added one row, so the project's count before this change is 9,819 on either commit.

## Review Focus

- `Targets_ManifestTarget_WritesTheLinesOfVersion2InTheirOrder` still holds the three one-line properties, and its comment now gives the reason the deleted theory's did.
- The comment of `Targets_EveryTarget_MakesOnlyItemTypesThatStartWithSqlSourceOrAreTheSdks` stands alone.
- The stronger regex flags metadata anywhere inside a `$(...)`, nested pairs included, and nothing after the `$(...)` closes, such as an item transform that follows a property.
- The exception is the one value of `SqlSource.targets:47`, by its exact text, and the architecture page lists what it costs.

---

### Task 0: The guard's "before" half

- [x] Run time of `dotnet test --project tests/SqlSource.Tests` on `335a4e65`: 9,819 tests, 0 skipped, 8 min 50 s and then 6 min 19 s, on a machine shared with other phases' sessions.

### Task 1: Apply the findings

**Files:**
- Modify: `tests/SqlSource.Tests/Package/BuildFileTests.cs`
- Modify: `docs/superpowers/specs/2026-11-13-test-cleanup-epic-design.md` (row 78's state)

- [x] **Step 1 (F-1-02, delete):** Remove `Targets_ManifestTarget_WritesAPropertyOfTheSdkOnOneLine`, and carry its comment's reason, that a line break inside a value would end its line of the manifest, to the comment of `Targets_ManifestTarget_WritesTheLinesOfVersion2InTheirOrder`.
- [x] **Step 2 (F-1-03, delete):** Remove `Targets_ManifestTarget_MakesOnlyItemTypesThatStartWithSqlSource`, and move its comment's sentence on the prefix to the comment of `Targets_EveryTarget_MakesOnlyItemTypesThatStartWithSqlSourceOrAreTheSdks`, in place of "The same for the item types of every target."
- [x] **Step 3 (F-1-01, strengthen):** `MetadataInAPropertyFunction` becomes `\$\((?>[^()%]+|%(?!\()|\((?<depth>)|\)(?<-depth>))*%\(`: each `(` opens a depth and each `)` closes one, and a `)` with none to close ends the `$(`.  The test then fails on `SqlSource.targets:47`.
  Review R2-F1: a quoted string that holds no `%(` is then read as one token, for each of `'`, `"` and `` ` ``, as MSBuild skips quoted text when it looks for the closing parenthesis, so that a quoted `)` cannot end the `$(` early; a quote without its pair is read as any other character.
- [x] **Step 4 (F-1-01, by p78 Q1):** The owner chose B: name `SqlSource.targets:47` as the rule's one exception, with no change to the targets.  The test leaves out the value `Escaped("%(Identity)")`, the escaped folder of `SqlSourceFindBuildFolders`, with a comment why.  `docs/architecture/msbuild-and-manifest.md` adds to the fallback folders' limits a name that holds an unpaired `"` or `` ` ``, or a `,`, its search section says the test forbids metadata in a property function but there, and the package-brought assemblies' "never" is scoped to their target.  A hand check with `dotnet msbuild` of a target holding the same expression over `NuGetPackageFolders` showed what each does: a `` ` `` makes the whole expression the value, whose `#` and `;` end what the compiler reads, a comma parts the name into two arguments and lists another folder, `C:\com,ma\pkgs` as `C:\com\ma\pkgs\`, and a `'` is listed as written.  Review R1-F1 corrected the first version, which named the `'` from a probe that wrote the folder straight into an item's `Include`, where a `'` does break it, unlike a `'` that comes from `NuGetPackageFolders`.
- [x] **Step 5:** Set row 78 of the epic's table to `done`, and run `./format.sh`.

### Task 2: The guard's "after" half

- [x] **Step 1:** A hand check: the old regex passes `SqlSource.targets:47` and the new one fails on it; a value of an item transform after a property, `$(A)|@(B->'%(C)')`, does not match.  After R2-F1, the value `$(SqlSourceManifestFile.Replace(')', '_').Replace('a', %(Identity)))`, written in place of `SqlSourceToolManifestArgument` in the targets copied to the test output, fails the test, which the regex before R2-F1 passed; with the copy put back, the 65 tests of `BuildFileTests` pass, and over the build files the regex still flags only line 47.
- [x] **Step 2:** Run time of `dotnet test --project tests/SqlSource.Tests`, on the same shared machine: 9,815 tests, 0 skipped, 6 min 42 s, against 8 min 50 s and 6 min 19 s before.  The four fewer tests are the three rows of F-1-02 and the fact of F-1-03; they take milliseconds, so the difference is the machine's load.
- [ ] **Step 3:** The pull request gives the change, each removed test beside its cover, and the run times.
