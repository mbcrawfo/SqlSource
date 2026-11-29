# Describer revision: warn only when a sidecar is out of date

## Intent

Today every release of SqlSource makes every committed sidecar warn with `SQLSRC240`, because each entry's `toolVersion` differs from the package's.  A project that treats warnings as errors must run `describe` after every update, even when the new release would write exactly the same sidecars.  The tool adds to the cost: an entry of another `toolVersion` is not current, so the first `describe` after an update sends every query to the database again and rewrites every sidecar.

The owner wants an update to be silent unless the new release would describe a query differently.  When it would, a warning is wanted, and breaking a warnings-as-errors build is acceptable: that is the point of it.

## Goals

- Updating SqlSource to a release whose describer writes the same entries gives no diagnostic, and `describe` neither sends a query to the database nor rewrites a sidecar because of the update.
- Updating to a release whose describer of an engine writes different entries warns once for each sidecar that holds an entry of that engine, and `describe` describes those entries again.
- A maintainer cannot change what a describer writes without saying so: a test fails until they do.

## Non-goals

- Detecting at build time whether a fresh `describe` would really write something different.  The build has no database; only `describe --check` compares with one, and it stays the exact check.
- Narrowing a raise to the entries it could affect.  A raise warns for every entry of that engine, including queries the change cannot touch; the owner accepted this.
- Changing `formatVersion`, `SQLSRC238` or `SQLSRC239`.  Whether a file can be read stays their job.

## Anti-goals

- The release that ships this warns on every existing sidecar.  It must not.
- A tool update that rewrites sidecars nobody changed: a large diff on every release is part of the annoyance.

## Constraints

- The sidecar format is pre-1.0 and changes in place (`docs/architecture/sidecar-format.md`, *Compatibility*): `formatVersion` stays 1, `schemas/sidecar-v1.schema.json` is edited, and writer, reader, schema and examples change in one pull request.
- An entry's version key stands between `hash` and `database`, so git reports a conflict when one branch's update rewrote an entry and another changed its query or database.  The new key takes over that place and that job.
- The tool and the package keep one version (`docs/publishing.md`).
- The repository rules of `AGENTS.md` apply: user docs describe effects, every doc a change makes wrong is updated in the same pull request, tech debt and deferred work are recorded.

## Approaches

| | Approach | Trade-off |
|----|----|----|
| **A (chosen)** | A describer revision for each engine, recorded on each entry; the warning and `describe`'s currency compare it instead of the release version | Exact about which releases matter and independent of release numbers; needs a maintainer to raise it, which a test enforces |
| B | Compare only `major.minor` of `toolVersion`, and promise that only a minor or major release changes describer output | No new key, but ties release numbers to the describer; before 1.0 nearly every release is a minor, so it only halves the annoyance |
| C | Drop `SQLSRC240` and rely on `describe --check` in CI | The only exact check, but warns nobody who does not run it and needs a database in CI |

A fourth, a revision computed from a hash of the recorded fixtures, was dropped: adding a fixture would change it, and warn on a release that changed nothing.

The owner chose A.

## The design

### The revision

- Each engine the tool describes, `postgres` and `mssql` today, has a describer revision: a positive integer in one table that the generator and the tool share, in `src/SqlSource` (the tool links the generator's assembly, as it does for `PackageVersion`).  The two are independent: a change to one describer raises only its own.
- It is raised by a pull request that changes, for some query and schema, what that engine's describer writes in a key the generator reads or `--check` compares (the keys `SidecarComparer.FindDifference` compares, listed in `sidecar-format.md`, *What `--check` compares*).  That includes making the generator read a key it ignored before, since older entries lack its value.
- It is not raised for a change to informational keys only (`plan`, `tableMatch`, `typeSource`, `nullableSource`, `serverVersion`, `identity`, `computed`), to the generator, to the tool's other commands or to the docs.
- The first revision of each engine is 1, and is the describer as released in 0.2.1.  If a describer's output changes before this ships, that engine starts at 2.  *(My call; see "Decided by me".)*
- This ships in 0.2.2, the current unreleased version.  At `d86a06b1` (version 0.2.2, every sidecar written again), no source or describer fixture has changed since `v0.2.1`, so both engines start at 1.  That commit is the problem itself: 172 sidecars rewritten for a version number alone.

### The sidecar

- Each entry gets a new key, `describerRevision` *(name is the builder's)*, an integer, written between `hash` and `database` in place of `toolVersion`'s current spot.  `toolVersion` moves after it, or elsewhere in the entry, and stays informational.
- An entry without the key reads as a revision derived from its own `toolVersion` (the owner decided this after review): 1 when its `major.minor.patch` prefix is 0.2.1 or later, 0 when it is earlier or cannot be parsed.  An entry that 0.2.1 or a later tool wrote is current against a describer that has not changed since, and one that 0.2.0 or 0.1.0 wrote warns `SQLSRC240` and is described again, since the describer changed in 0.2.1.  Making the key required would turn every existing sidecar into `SQLSRC237`, against the anti-goal.
- The file's `toolVersion` and each entry's `toolVersion` stay, as information: which release last wrote the file and which described the entry.  Nothing compares them.
- An entry of an engine the reader does not know is not checked for a revision: it is already `SQLSRC242`.

### The build

- `SQLSRC240` warns when an entry's revision is lower than its engine's revision in the package.  It stays once per sidecar, at the key of the first such entry.  The file-start location goes away with the file-level comparison.
- The message names the release that described the entry, from its `toolVersion`, and the engine, and says to run `describe`.  For example: `The entry of 'GetUser' was described by sqlsource 0.2.1, and SqlSource 0.2.3 describes postgres queries differently.  Run 'sqlsource describe' with sqlsource 0.2.3.`  It does not name the revision number, which is an internal value.
- An entry whose revision is higher than the package's (written by a newer tool than the package) gives no diagnostic: `formatVersion` already guarantees that the file can be read.
- The warning cannot be cleared by a tool older than the package, which writes its own, lower revision.  So the message also names the package's version and says to run `describe` with the tool of that version: the two share a version, so no table of releases is needed.
- A difference of `toolVersion` alone, between the tool and the package or between an entry and the package, gives no diagnostic.

### The tool

- An entry is current when its `hash` and `database` match and its revision equals the tool's revision for its engine (`SidecarEntry.IsCurrentFor`).  `toolVersion` no longer counts.
- **A tool never writes over a newer tool's work unless told to.**  A sidecar that holds an entry of a higher revision than the tool's for that engine is treated as a sidecar of a higher `formatVersion` is today: a run that writes reports `SQLSRC221`, leaves the file as it is, and counts every query of its `.sql` file that it was asked to describe as failed.  The owner asked for this: an older tool must not quietly undo what a newer one wrote, and would otherwise write such an entry back without the keys its reader skipped.  `SQLSRC221`'s title and message widen from "format" to "a newer tool", and its fix stays "update the tool".
- **A new option, `--overwrite-newer` *(name is mine)*, is the explicit action.**  With it, the tool describes again every entry of a higher revision in the files it would write, at its own revision, and writes a file of a higher `formatVersion` in its own format, instead of reporting `SQLSRC221`.  It is separate from `--force`, which describes current entries again after a schema change.  It combines with the run's file and query filters like `--force` does.  A newer package then warns with `SQLSRC240` or reports `SQLSRC239`, which is the honest outcome of a deliberate downgrade.
- A kept entry keeps its own `toolVersion`; an entry described in the run gets the tool's.
- Updating the tool rewrites no sidecar in which no entry was described again.  The file-level `toolVersion` changes only when the file is written for another reason.  How that is arranged is the builder's (for example, the target keeps the file's `toolVersion` when every entry was kept), but the outcome is fixed: no diff from an update alone.
- `--check` keeps its comparison; it does not compare the revision.  It already describes every query, so it finds any real difference.

### The guard

- **Every new or changed fixture case forces a decision** (the owner's choice).  A committed file for each engine holds its revision and, for each fixture case under `tests/SqlSource.Tool.Tests/Fixtures/Describers/<engine>/`, a fingerprint of the compared keys of its `expected.json`.  A test fails on any case whose fingerprint is not the committed one: a new case, a changed case, or a removed one.
- Updating the file is the decision, and it records which way it went: either the engine's revision is raised, or the file records a written reason that the change alters nothing a user's entries hold (a new case that shows behaviour already shipped, a re-recording on a new default image, a removed case).  A reviewer sees the decision in the diff.  How the file is updated, by hand or by a script that requires the reason, is the builder's.
- Fingerprinting only the compared keys means a change to an informational key, or to `serverVersion` when the default image moves, needs no decision.
- The guard catches only what the fixtures exercise.  Its gap, a describer change that no fixture case shows, is recorded as tech debt in the same pull request.
- A maintainer's rule goes into the AGENTS.md of the describers (`src/SqlSource.Tool/Describing/` or the describers' own folders): a change to what a describer writes raises its engine's revision.  `docs/architecture/` explains the revision.

### The repository

- The eight project files and two example projects that list `SQLSRC240` in `WarningsNotAsErrors` drop it, with their comments, and `examples/AGENTS.md`, the examples' READMEs, `tests/DatabaseTests/Postgres/README.md` and `tests/DatabaseTests/SqlServer/README.md` stop mentioning it.  A raise of the revision now writes the sidecars in the same pull request, so the exemption has nothing left to cover.
- `RealisticGeneration` stops letting `SQLSRC240` through, and `RealisticGenerationTests` loses the case of a raised `VersionPrefix`.
- `docs/publishing.md` step 7 no longer asks for `tools/describe-end-to-end.sh` after a release.  The procedure for raising a revision says to run it, and `tools/record-fixtures.sh` for the fixtures.
- `check-package-install.sh` copies an example's sidecar because it is current for the tool of `VersionPrefix`; under the new rule it is current by revision, and `tools/README.md` says so.

### The docs

User docs (`site/`), architecture docs and the AGENTS.md files that this makes wrong are updated in the same pull request.  At least: `site/diagnostics.md#sqlsrc240` (title, what it means, the fix; the `WarningsNotAsErrors` example goes, or stays only as a choice a project may make), `site/reference/sidecars.md` (the list of checks, *Sidecars in git*, *Describing again*), `site/reference/errors.md`, `site/diagnostics.md#sqlsrc221`, `site/reference/cli.md` and `site/reference/describing.md` (for `--overwrite-newer`), `site/start/keep-up-to-date.md` (what an update asks of a user), `src/SqlSource.Tool/README.md` if it says an update needs a `describe`, `docs/architecture/sidecar-format.md`, `docs/architecture/generator.md`, `docs/architecture/tool.md`, `src/SqlSource.Tool/Describing/AGENTS.md`, `src/SqlSource/AnalyzerReleases.Unshipped.md` for the changed rule, and `schemas/sidecar-v1.schema.json` with the examples of `tests/SqlSource.Tests/Snapshot/Examples/`.  `README.md` is the owner's: anything it needs is brought to them.  The site says what a user sees ("a release that describes your queries differently warns until you run `describe`"), never "revision".

## Decided by me

- The first revision is 1, equal to 0.2.1's describer; an absent key reads as 1 only when the entry's `toolVersion` is 0.2.1 or later, and as 0 before that, because the describer changed between 0.2.0 and 0.2.1.  Entries of 0.2.1 are current; those of 0.2.0 and earlier warn once.
- An entry of a higher revision is silent to an older package.  An older tool stops at it with `SQLSRC221` unless given `--overwrite-newer` (the owner chose an explicit action; the name, the reuse of `SQLSRC221`, and that the option also covers a higher `formatVersion` are mine).
- The message names the package's version as the tool to run, since a tool older than the package cannot clear the warning.
- The message names the entry's `toolVersion` and the engine, not the revision.
- The guard fingerprints only the compared keys of each fixture's `expected.json`, and a re-recording on a new image is a decision like any other, with its reason, rather than a special case.
- `--check` does not compare the revision.

## Left to the builder

- The key's name and the exact layout of the entry, within the conflict rule above.
- How the tool avoids rewriting a file whose entries were all kept.
- The form and place of the guard's committed file, how a decision is recorded in it, and the place of the revision table.
- The exact wording of the message and of the docs, within the rules of `AGENTS.md`.
- The tests of each change.
