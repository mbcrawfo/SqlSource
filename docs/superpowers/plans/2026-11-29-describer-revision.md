# Describer Revision Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `SQLSRC240` and `describe`'s re-describing are driven by a per-engine describer revision instead of the release version, so a release that does not change what a describer writes is silent.

**Architecture:** A shared table `DescriberRevisions` in `src/SqlSource/Snapshot/` gives each engine's revision.  Every sidecar entry records `describerRevision`.  The generator warns on a lower one; the tool keeps an entry of an equal one, refuses a file with a higher one (`SQLSRC221`) unless `--overwrite-newer`, and leaves a file alone when it described nothing in it.  A test over the describer fixtures forces a recorded decision for every new or changed case.

**Tech Stack:** C# (netstandard2.0 generator, net8.0 tool), xUnit + Shouldly, JSON Schema, Markdown docs.

**Spec:** `docs/superpowers/specs/2026-11-29-describer-revision-design.md`

## Global Constraints

- Root `AGENTS.md` applies: every commit passes `./pre-commit-validation.sh` (run after the last edit of the commit); a change that makes a doc wrong updates it in the same commit; user docs (`site/`, `src/SqlSource.Tool/README.md`) describe effects and never say "revision"; `README.md` is the owner's — bring needed changes to them, do not edit.
- `formatVersion` stays 1; `schemas/sidecar-v1.schema.json` is edited in place (pre-1.0 rule of `docs/architecture/sidecar-format.md`).
- Engines: `SidecarValues.Engine.Postgres` = `"postgres"`, `SidecarValues.Engine.SqlServer` = `"mssql"`.  Both revisions start at **1**.  An entry without the key reads as **1**.
- Entry key order: `hash`, `describerRevision`, `toolVersion`, `database`, then as today.  The revision line must stay adjacent to both `hash` and the line before `database`, so a merge of a raise with a query or database change conflicts.
- Option name: `--overwrite-newer`.  Diagnostic ids keep their numbers: `SQLSRC240` (generator, warning, configurable), `SQLSRC221` (tool, error).
- `VersionPrefix` is `0.2.2`, above the latest tag `v0.2.1`: no version change.
- Commit messages end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus

1. **A 0.2.x sidecar with no `describerRevision`** — the package must read it as current (no `SQLSRC240`) and the tool must neither re-describe nor rewrite it.  Pinned by Task 1 (reader) and Task 3 (`Decide_AllEntriesKeptWithoutRevisionKey_IsUnchanged`).
2. **A file whose only difference is the file-level or an entry's `toolVersion`** — after an update, `describe` must report it unchanged.  Pinned by Task 3 (`Decide_NothingDescribedAndSameQueries_IsUnchanged`).
3. **A merge leaving one stale entry among current ones** — one warning, at that entry's key, naming that entry.  Pinned by Task 2.
4. **An older tool and a sidecar that needs no entry any more but holds a newer entry** — the file must not be deleted without `--overwrite-newer`.  Pinned by Task 3.
5. **An entry of an engine neither table knows** (`SQLSRC242` territory) — no `SQLSRC240`, never current to the tool, never `SQLSRC221`.  Pinned by Tasks 1, 2 and 3.

---

### Task 1: The revision in the sidecar model, reader, writer and schema

**Files:**
- Create: `src/SqlSource/Snapshot/DescriberRevisions.cs`
- Modify: `src/SqlSource/Snapshot/SidecarKeys.cs`, `SidecarEntry.cs`, `SidecarWriter.cs`, `Reading/SidecarReader.cs`, `src/SqlSource.Tool/Describing/EntryBuilder.cs`, `src/SqlSource.Tool/Bundles/EntryDifferences.cs` and `ExpectedFile.cs` if they construct entries, `schemas/sidecar-v1.schema.json`
- Modify (test data): every committed sidecar-format JSON under `tests/` and `examples/` (≈262 files: `*.sql.json`, the describer fixtures' `expected.json`, the bundles' sidecars, `tests/SqlSource.Tests/Snapshot/Examples/*.json`)
- Modify (test helpers): `tests/SqlSource.Tests/Snapshot/SidecarFaker.cs`, `tests/SqlSource.Testing/Snapshot/TestSidecars.cs`, `tests/SqlSource.Tests/Generation/Types/QueryTyperTests.cs`
- Test: `tests/SqlSource.Tests/Snapshot/Reading/SidecarReaderTests.cs`, `tests/SqlSource.Tests/Snapshot/SidecarWriterTests.cs`, `tests/SqlSource.Tests/Snapshot/SidecarEntryTests.cs` (create if absent), `tests/SqlSource.Tool.Tests/Describing/EntryBuilderTests.cs`
- Docs: `docs/architecture/sidecar-format.md` (*What is written*, *Reader rules* 4, *Compatibility*)

**Interfaces:**
- Produces:
  - `internal static class DescriberRevisions { public const int Postgres = 1; public const int SqlServer = 1; public const int Absent = 1; public static int? Of(string engine); }` — `Of` matches `SidecarValues.Engine.*` ordinally, null for any other engine.
  - `SidecarKeys.DescriberRevision = "describerRevision"`.
  - `SidecarEntry` gains positional `int DescriberRevision` right after `string ToolVersion`.
  - `SidecarEntry.IsCurrentFor(string hash, string database)` — hash ordinal-equal, database by `DatabaseName.Comparer`, and `DescriberRevisions.Of(Engine) == DescriberRevision` (false when `Of` is null).  The `toolVersion` parameter is removed.

- [ ] **Step 1: Write the failing tests**

```csharp
// SidecarReaderTests
[Fact] public void Read_EntryWithoutDescriberRevision_ReadsTheAbsentRevision()
    // entry JSON lacking the key → entry.DescriberRevision.ShouldBe(DescriberRevisions.Absent)
[Fact] public void Read_EntryWithDescriberRevision_ReadsItsValue()          // "describerRevision": 7 → 7
[Fact] public void Read_DescriberRevisionNull_IsWrongType()                 // Error.Kind == WrongType, Argument "describerRevision"
[Fact] public void Read_DescriberRevisionString_IsWrongType()

// SidecarWriterTests
[Fact] public void Write_Entry_WritesDescriberRevisionBetweenHashAndToolVersion()
    // lines: "hash" then "describerRevision": N then "toolVersion" then "database"

// SidecarEntryTests
[Theory] [InlineData("postgres")] [InlineData("mssql")]
public void IsCurrentFor_RevisionOfItsEngine_IsTrue(string engine)
[Fact] public void IsCurrentFor_LowerRevision_IsFalse()       // DescriberRevision = Of(engine) - 1
[Fact] public void IsCurrentFor_HigherRevision_IsFalse()      // Of(engine) + 1
[Fact] public void IsCurrentFor_OtherToolVersion_IsTrue()     // ToolVersion "0.0.1", everything else current
[Fact] public void IsCurrentFor_UnknownEngine_IsFalse()       // Engine "oracle"

// EntryBuilderTests
[Fact] public void Build_Entry_HasTheRevisionOfItsEngine()    // DescriberRevision.ShouldBe(DescriberRevisions.Of(engine))
```

- [ ] **Step 2: Run them to verify they fail**

Run: `dotnet test tests/SqlSource.Tests --filter "FullyQualifiedName~Snapshot"` and `dotnet test tests/SqlSource.Tool.Tests --filter "FullyQualifiedName~EntryBuilderTests"`
Expected: compile errors (`DescriberRevisions`, `DescriberRevision` not defined).

- [ ] **Step 3: Implement**

`DescriberRevisions` as above, with a doc comment pointing at `docs/architecture/sidecar-format.md#describer-revision`.  Reader: an integer when present, `orNull: false`; absent → `DescriberRevisions.Absent`; not required.  Writer: always writes it, in the order of Global Constraints; update the comment above the three keys.  `EntryBuilder`: `DescriberRevisions.Of(canonical dialect) ?? throw` (the tool only describes the engines it knows).  Fix the other constructions; in `RunDecisions.Decide` call `entry.IsCurrentFor(hash, database)`.

- [ ] **Step 4: Rewrite the committed test data**

Insert `"describerRevision": 1,` on the line after every entry's `"hash"` line, at the hash line's indentation, in every committed sidecar-format JSON under `tests/` and `examples/` (a one-off script in the scratchpad; not committed).  Then add `describerRevision` to the schema's entry: `"type": "integer", "minimum": 0`, not in `required`, placed after `hash` in `properties`, with a `description` saying what it means and that absent reads as 1.

- [ ] **Step 5: Run the tests**

Run: `dotnet test tests/SqlSource.Tests` and `dotnet test tests/SqlSource.Tool.Tests`
Expected: PASS, including `SidecarSchemaTests`, `SidecarWriterTests` round-trips and the fixture/bundle replays.

- [ ] **Step 6: Update `docs/architecture/sidecar-format.md`**

*What is written*: `describerRevision` and the new key order, and that it replaces `toolVersion` as the key that decides currency.  *Reader rules* 4: it is refused as `null` like `bindName`, absent reads as 1.  Add a section `## Describer revision` (anchor used in code comments): what it versions, when it is raised (a change to a key `SidecarComparer.FindDifference` compares, or the generator reading a key it ignored), when not (informational keys, generator, docs), and that each engine has its own.  Also change the currency bullet of *Versions* ("An entry is current when…") and its row in `docs/architecture/tool.md`, since `IsCurrentFor` changes in this task; Task 3 does the rest of those two pages.

- [ ] **Step 7: Validate and commit**

Run: `./pre-commit-validation.sh` → all run checks pass.
```bash
git add -A src schemas tests examples docs/architecture/sidecar-format.md
git commit -m "feat: record a describer revision on each sidecar entry"
```

---

### Task 2: SQLSRC240 warns on an older describer revision

**Files:**
- Modify: `src/SqlSource/Generation/Sidecars/SidecarFileChecks.cs`, `src/SqlSource/Diagnostics/SqlDiagnostics.cs` (`SQLSRC240` descriptor), `src/SqlSource/AnalyzerReleases.Unshipped.md`
- Test: `tests/SqlSource.Tests/Generator/SidecarTests.cs`, `tests/SqlSource.Tests/Diagnostics/SqlDiagnosticsTests.cs` if it pins the title
- Docs: `site/diagnostics.md#sqlsrc240`, `site/reference/sidecars.md` (list of checks and the paragraph after it, *Describing again* last bullet), `site/reference/errors.md` line for 240, `docs/architecture/generator.md` (the `SidecarFileChecks.Read` paragraph and the configurable-warnings line)

**Interfaces:**
- Consumes: `DescriberRevisions.Of`, `SidecarEntry.DescriberRevision` (Task 1).
- Produces: descriptor field renamed `SqlDiagnostics.SidecarEntryDescribedEarlier`; id `SQLSRC240`, title `Sidecar entry was described by an earlier version of SqlSource`, warning, configurable, message format (exact):
  `"The entry of '{0}' was described by sqlsource {1}, and SqlSource {2} describes {3} queries differently.  Run 'sqlsource describe' with sqlsource {2}."` — args: entry name, entry `toolVersion`, `PackageVersion.Prefix`, entry engine.

- [ ] **Step 1: Write the failing tests** (replace the two existing `SQLSRC240` tests)

```csharp
[Fact] public void Entry_OfLowerRevision_WarnsAtItsKey()
    // sidecar with "describerRevision": 0 on GetUser, toolVersion "0.1.0"
    // diagnostic text == $"SQLSRC240 {path}.json(L,C)-(L,C): The entry of 'GetUser' was described by sqlsource 0.1.0, and SqlSource {PackageVersion.Prefix} describes postgres queries differently.  Run 'sqlsource describe' with sqlsource {PackageVersion.Prefix}."
    // severity Warning; generated code is still produced
[Fact] public void Entries_TwoOfLowerRevision_WarnOnceAtTheFirst()
[Fact] public void Entry_OfOtherToolVersionAndCurrentRevision_GivesNoDiagnostic()   // entry and file toolVersion "99.0.0"
[Fact] public void Entry_WithoutRevisionKey_GivesNoDiagnostic()
[Fact] public void Entry_OfHigherRevision_GivesNoDiagnostic()
[Fact] public void Entry_OfUnknownEngine_GivesNoSqlsrc240()                         // SQLSRC242 only
```

- [ ] **Step 2: Run to verify they fail**

Run: `dotnet test tests/SqlSource.Tests --filter "FullyQualifiedName~Generator.SidecarTests"`
Expected: FAIL (old message / warning on toolVersion).

- [ ] **Step 3: Implement**

In `SidecarFileChecks`, replace `OtherToolVersion` and `IsThisTools` with a search for the first entry whose `DescriberRevisions.Of(entry.Engine)` is non-null and greater than `entry.DescriberRevision`, located at `file.EntryLocations[index]`.  Update the class and method comments, and the descriptor's comment (why it is a warning: the entry is still read).  `AnalyzerReleases.Unshipped.md`: a `### Changed Rules` table row for `SQLSRC240`, same category and severity, noting the new title.

- [ ] **Step 4: Run tests**

Run: `dotnet test tests/SqlSource.Tests`
Expected: PASS, including the test in `tests/SqlSource.Repository.Tests/Diagnostics/` once the docs are updated (Step 5).

- [ ] **Step 5: Update the docs listed above**

`site/diagnostics.md#sqlsrc240`: the new title; when it appears (an update to a release that describes that engine's queries differently, or a merge that brings in such an entry); one warning per sidecar at the first such entry; the console sample with the new message; the fix (run `describe` with the tool of the package's version, commit); keep the `NoWarn`/`WarningsNotAsErrors` paragraph as a project's choice.  No word "revision".

- [ ] **Step 6: Validate and commit**

Run: `./pre-commit-validation.sh` → pass.  Commit `feat: warn with SQLSRC240 only when a release describes differently`.

---

### Task 3: The tool keeps current entries, refuses newer ones, and leaves untouched files

**Files:**
- Modify: `src/SqlSource.Tool/Describing/RunDecisions.cs`, `SidecarOnDisk.cs`, `FileOutcomes.cs`, `DescribeOptions.cs`, `DescribeRun.cs`, `src/SqlSource.Tool/DescribeCommand.cs`, `src/SqlSource/Diagnostics/ToolDiagnostics.cs` (`SQLSRC221`), `src/SqlSource.Tool/Describing/SidecarCheck.cs` (its `Update` help comment, if the help text changes)
- Test: `tests/SqlSource.Tool.Tests/Describing/RunDecisionsTests.cs`, `FileOutcomesTests.cs`, the describe command's usage tests (find with `grep -rn "\-\-force" tests/SqlSource.Tool.Tests`)
- Docs: `site/diagnostics.md#sqlsrc221`, `site/reference/cli.md` (synopsis and options table), `site/reference/describing.md`, `site/reference/sidecars.md` (*Sidecars in git* tool-update procedure and its paragraph, *Describing again* version bullet), `site/start/keep-up-to-date.md` (what an update asks), `src/SqlSource.Tool/README.md` (only if it says an update needs `describe`), `docs/architecture/tool.md` (the deciding table and file outcomes), `docs/architecture/sidecar-format.md` (*Versions*: both tables), `src/SqlSource.Tool/Describing/AGENTS.md` (the "never leaves an older tool's entry" rule becomes "older revision", and add: a run never writes over a newer entry without `--overwrite-newer`)

**Interfaces:**
- Consumes: `SidecarEntry.IsCurrentFor(hash, database)`, `DescriberRevisions.Of` (Task 1).
- Produces:
  - `SidecarOnDisk.NewerEntry : SidecarEntry?` — the first entry of `Sidecar` whose revision is above `DescriberRevisions.Of(entry.Engine)` (null when `Of` is null).
  - `DescribeOptions.OverwriteNewer : bool { get; init; }`.
  - `RunDecisions.Decide(RunPlan plan, RunMode mode, bool overwriteNewer, ICollection<ToolDiagnostic> errors)`.
  - `FileOutcomes.Decide(ImmutableArray<FileWork> files, bool mayDelete, bool overwriteNewer, Func<string, SidecarOnDisk> read)`.
  - `SQLSRC221` title `Sidecar was written by a newer tool`, message format `"'{0}' was written by a newer tool: {1}"`, with `{1}` one of (exact):
    - `"it has format {n}, and this tool writes format {m}"`
    - `"the entry of '{name}' was described by sqlsource {toolVersion}, which describes {engine} queries differently"`
    and two help lines: `update the SqlSource.Tool package` and `or run 'dotnet sqlsource describe --overwrite-newer' to write it with this tool`.

- [ ] **Step 1: Write the failing tests**

```csharp
// RunDecisionsTests
[Fact] public void Decide_EntryOfOtherToolVersionAndCurrentRevision_IsSkipped()
[Fact] public void Decide_EntryOfLowerRevision_IsDescribed()
[Fact] public void Decide_SidecarWithNewerEntry_Reports221AndFailsItsSelectedQueries()
    // errors has one SQLSRC221 whose text contains "the entry of 'GetUser' was described by sqlsource 9.9.9"
[Fact] public void Decide_SidecarWithNewerEntry_WithOverwriteNewer_DescribesItAgain()   // no error; state ToDescribe
[Fact] public void Decide_NewerFormat_WithOverwriteNewer_ReportsNothing()               // queries ToDescribe
[Fact] public void Decide_SidecarWithNewerEntry_UnderCheck_ReportsNothing()

// FileOutcomesTests
[Fact] public void Decide_NothingDescribedAndSameQueries_IsUnchanged()
    // on-disk file toolVersion "0.0.1", entries current; action Unchanged though the text would differ
[Fact] public void Decide_AllEntriesKeptWithoutRevisionKey_IsUnchanged()
[Fact] public void Decide_NothingDescribedButAnEntryDropped_Writes()   // disk has an entry for a removed query
[Fact] public void Decide_OneDescribed_WritesWithThisToolsVersion()    // target ToolVersion == PackageVersion.Prefix
[Fact] public void Decide_NoEntryNeededAndNewerEntry_IsNotDeleted()
[Fact] public void Decide_NoEntryNeededAndNewerEntry_WithOverwriteNewer_IsDeleted()

// usage tests
[Fact] public void OverwriteNewer_IsReadIntoTheOptions()
```

- [ ] **Step 2: Run to verify they fail**

Run: `dotnet test tests/SqlSource.Tool.Tests --filter "FullyQualifiedName~RunDecisionsTests|FullyQualifiedName~FileOutcomesTests"`
Expected: compile errors on the new signatures.

- [ ] **Step 3: Implement**

`RunDecisions`: a run that writes and lacks `overwriteNewer` reports `SQLSRC221` for `NewerFormat` or `NewerEntry` and fails the file's selected queries (as `newerFails` does today); with `overwriteNewer` it reports nothing and currency does the rest (a newer entry is not current).  `FileOutcomes`: deletion also skips a file with a `NewerEntry` unless `overwriteNewer`; after building the target, the action is `Unchanged` when no query of the file is `Described`, `file.OnDisk?.Sidecar` is not null, and its entry names equal the target's in order; otherwise as today.  `DescribeCommand`: `OverwriteNewerOption = "--overwrite-newer"`, a bool option accepted wherever `--force` is, read into `DescribeOptions.OverwriteNewer`; `DescribeRun` passes it to both steps.  Update the doc comments on these methods.

- [ ] **Step 4: Run tests**

Run: `dotnet test tests/SqlSource.Tool.Tests`
Expected: PASS.

- [ ] **Step 5: Update the docs listed above**

The tool-update procedure in *Sidecars in git* becomes: after a merge, run `describe`; an update alone writes nothing unless the release describes differently.  `keep-up-to-date.md` says an update needs `describe` only when the build warns `SQLSRC240`.  `cli.md` and `describing.md` document `--overwrite-newer` (when to use it: deliberately going back to an older tool).  `SQLSRC221` page covers both causes and the option.

- [ ] **Step 6: Validate and commit**

Run: `./pre-commit-validation.sh` → pass.  Commit `feat: describe again only on a describer change, and never over a newer one`.

---

### Task 4: The guard that forces a decision on every fixture change

**Files:**
- Create: `tests/SqlSource.Tool.Tests/Fixtures/Describers/postgres/revision.json`, `tests/SqlSource.Tool.Tests/Fixtures/Describers/mssql/revision.json`
- Create: `tests/SqlSource.Tool.Testing/Fixtures/FixtureFingerprint.cs`
- Test: `tests/SqlSource.Tool.Tests/Describing/DescriberRevisionGuardTests.cs`
- Docs: `docs/architecture/sidecar-format.md#describer-revision` (how the guard works and how to record a decision), `src/SqlSource.Tool/Describing/Postgres/AGENTS.md` and `src/SqlSource.Tool/Describing/SqlServer/AGENTS.md` (one rule each: a change to what the describer writes raises `DescriberRevisions.<Engine>` and its `revision.json`, or records a reason; link the architecture section), `tests/DatabaseTests/Postgres/README.md` and `tests/DatabaseTests/SqlServer/README.md` (the fixtures' recording procedure ends by updating `revision.json`), `docs/tech-debt/TD-0123-describer-revision-guard-sees-only-the-fixtures.md` and its row in `docs/tech-debt/README.md` (confirm 0123 is the next free id)

**Interfaces:**
- Consumes: `SidecarReader.Read`, `SidecarWriter.Write`, `DescriberRevisions` (Task 1), `FixtureCases.Of(engine)`.
- Produces: `internal static class FixtureFingerprint { public static string Of(string expectedJson); }` — reads the one entry, sets `NameSpan = default`, `ToolVersion = ""`, `DescriberRevision = 0`, `ServerVersion`, `Plan`, `TableMatch` to null, each parameter's `TypeSource` and each column's `NullableSource`, `Identity`, `Computed` to null, writes it as a `Sidecar(1, "", [entry])` with `SidecarWriter.Write`, returns lowercase hex SHA-256 of the UTF-8 text.
- `revision.json` shape:
  ```json
  { "revision": 1, "cases": { "<case name>": { "fingerprint": "<hex>", "reason": "<text>" } } }
  ```
  Initial `reason` for every case: `"recorded at revision 1"`.

- [ ] **Step 1: Write the failing tests**

```csharp
[Theory] [InlineData("postgres")] [InlineData("mssql")]
public void Guard_Revision_IsTheEnginesRevision(string engine)          // revision.json "revision" == DescriberRevisions.Of(engine)
[Theory] [InlineData("postgres")] [InlineData("mssql")]
public void Guard_Cases_AreTheFixtureCases(string engine)               // key set == FixtureCases.Of(engine) names
[Theory] [MemberData(nameof(Cases))]
public void Guard_Case_HasTheFingerprintOfItsExpectedJson(string engine, string name)
    // failure message: $"{engine}/{name} changed (fingerprint {actual}).  Raise DescriberRevisions.{Engine} and the revision of revision.json, or record a reason that no user's entry changes; see docs/architecture/sidecar-format.md#describer-revision"
[Theory] [MemberData(nameof(Cases))]
public void Guard_Case_HasAReason(string engine, string name)           // non-blank
[Fact] public void Fingerprint_IgnoresServerVersionAndProvenance()        // two texts differing only there → equal
[Fact] public void Fingerprint_ChangesWithAColumnsNullability()           // nullable true vs false → differ
```

- [ ] **Step 2: Run to verify they fail**

Run: `dotnet test tests/SqlSource.Tool.Tests --filter "FullyQualifiedName~DescriberRevisionGuardTests"`
Expected: FAIL (no `FixtureFingerprint`, no `revision.json`).

- [ ] **Step 3: Implement `FixtureFingerprint.Of` and generate both `revision.json` files**

Generate the files from the fingerprints (a scratchpad script or a temporary test), keys sorted ordinally, two-space indent, trailing newline.  Make sure the test project copies `revision.json` to the output with the fixtures, and that `FixtureCases` still treats it as no case.

- [ ] **Step 4: Run tests**

Run: `dotnet test tests/SqlSource.Tool.Tests`
Expected: PASS.  Then change one `nullable` in a copy of a fixture's `expected.json` locally, confirm `Guard_Case_HasTheFingerprintOfItsExpectedJson` fails with the message above, and revert.

- [ ] **Step 5: Docs and tech debt** as listed under Files.  The TD records that a describer change no fixture case shows passes the guard.

- [ ] **Step 6: Validate and commit**

Run: `./pre-commit-validation.sh` → pass.  Commit `test: make every describer fixture change record a revision decision`.

---

### Task 5: The repository no longer needs the SQLSRC240 exemption

**Files:**
- Modify: the `WarningsNotAsErrors` line and its comment in `tests/DatabaseTests/{Postgres,SqlServer,Postgres.SyncAsync,SqlServer.SyncAsync,Postgres.Npgsql8,SqlServer.SqlClient61,QueryMethodAllocation}/*.csproj` and `examples/{PostgresExamples,SqlServerExamples}/*.csproj`
- Modify: `tests/SqlSource.Tool.Testing/Realistic/RealisticGeneration.cs` (stop letting `SQLSRC240` through), `tests/SqlSource.Tool.Tests/Realistic/RealisticGenerationTests.cs` (drop the raised-`VersionPrefix` case)
- Docs: `tests/DatabaseTests/Postgres/README.md`, `tests/DatabaseTests/SqlServer/README.md` (the `WarningsNotAsErrors` sentences), `examples/PostgresExamples/README.md`, `examples/SqlServerExamples/README.md`, `examples/AGENTS.md` rule 5, `docs/publishing.md` step 7 (raising `VersionPrefix` no longer rewrites sidecars), `tools/README.md` (`check-package-install.sh`: the example entry is current by its describer revision, not by `VersionPrefix`)

- [ ] **Step 1: Remove the exemptions and the let-through**

- [ ] **Step 2: Verify the sidecars are what the tool writes**

Run: `tools/describe-end-to-end.sh`, then `git status --short`
Expected: no sidecar changes (Task 1's inserted lines equal what the tool writes).  If any differ, commit what the script wrote.

- [ ] **Step 3: Update the docs listed above**, and grep for leftovers:

Run: `grep -rn "SQLSRC240" --include='*.csproj' --include='*.md' --include='*.cs' . | grep -v "/bin/\|/obj/\|docs/superpowers"`
Expected: only the diagnostic's own code, tests and docs pages from Tasks 2–3.

- [ ] **Step 4: Validate and commit**

Run: `./pre-commit-validation.sh --full` (this reaches every project) → pass.  Commit `build: drop the SQLSRC240 exemption from the repository's projects`.

---

### Finish

- [ ] Run `branch-review:review` on the branch, address its findings, repeat until clean (root `AGENTS.md`, *Pull requests* 2).
- [ ] List for the owner anything `README.md` needs (e.g., a line saying an update no longer requires `describe`); do not edit it.
