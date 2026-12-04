# 0-6 - CI: at most ten jobs at once - implementation plan

Spec: [`2026-12-03-mysql-mariadb-0-6-ci-ten-jobs-design.md`](../specs/2026-12-03-mysql-mariadb-0-6-ci-ten-jobs-design.md).

**Goal:** `build.yml` and `nightly.yml` each start seven jobs together, every test and check of today still runs, and each pull step has a limit.

## What the code holds now, against the spec

- 0-5 merged `tools/pull-test-images.sh [engine ...] [image ...]` as the spec assumes: an engine word pulls that engine's default alone, and the engine words of `tools/test-scopes.txt` are `postgres` and `sqlserver`, the `key`s of the `test-database` rows.
- The runner marks a step that passes its `timeout-minutes` as failed, not cancelled (`StepsRunner.cs` of `actions/runner`: "has timed out", `TaskResult.Failed`), so `continue-on-error` holds and `!cancelled()` stays true.  The spec asks for that to be seen on the branch, so the first push carries a trial commit (a step limited to seconds, and `df` after the nightly's engine jobs), which the second push reverts.  The readings are taken on the second push's head.
- The header comment of `tools/pull-test-images.sh` names its callers, which change.  The comment is rewritten; the script's code is not.

## Tasks

1. **Tests first** (`tests/SqlSource.Repository.Tests`, `tests/SqlSource.Tests`).
   - `CiTestProjectsTests`: `StartingJobs(string workflow)` and `StartingJobs_OfEachWorkflow_AreAtMostTen`, with facts on made-up text pinning the reading (a job, a job with `needs:`, a matrix with `include:`, one with `os:`).
   - `SupportedVersionsTests`: one image pattern per engine, read from both workflows (`<key ending in image>: <literal tag>`, any case), replacing the nightly and floor patterns; a fact on made-up lines; `Reading_...` holds one image of each engine in `build.yml`.
   - `SqlServerStartTests.Workflow_SqlServerCrashes_SetsEachStepsFolderAndUploadsIt`, rows `build.yml` 2 and `nightly.yml` 4.
   - Run them: the job count and the crash fact fail on today's workflows.
2. **The PostGIS action** gains the output `image-id` and stops writing `POSTGIS_IMAGE_ID`.
3. **`build.yml`**: `checks`, `format`, `package`, `test` (two legs), `test-database` (two rows), `coverage` with `needs: [test, test-database]`, as the spec's tables and step lists say.
4. **`nightly.yml`**: `test`, `packages`, `roslyn-and-sqlfluff`, `test-postgres`, `test-sqlserver`, written out, no matrix for the engines.
5. **Green**: the three test classes, `tools/actionlint.sh`.
6. **Documents**: `.github/workflows/README.md` (rows, test images, artifacts, nightly, "Timing the runs"), `.github/AGENTS.md` (at most 6,650 bytes), `tools/AGENTS.md`, `tools/README.md`, the head comment of `tools/pull-test-images.sh`, `tests/AGENTS.md`, `tests/README.md`, `tests/DatabaseTests/README.md`, the READMEs and `AGENTS.md` of `QueryMethodAllocation`, `Postgres.SyncAsync` and `SqlServer.SyncAsync`, TD-0072's "Reading a crash", `docs/architecture/templater.md`, the head of `test_sqlfluff_end_to_end.py`, `CONTRIBUTING.md` where it names jobs, the outline's units table (0-6 `done`).
7. **Shared notes**: `0-6-notes.md`, the layout's rules for adding a job (for 1-3b and 5-10a).
8. **Validate and review**: `./format.sh`, `./pre-commit-validation.sh`, `branch-review:review` until clean.
9. **Push and measure**: first push with the trial commit; read the trial and `df`; revert it; push; five readings of `ci.yml` (`ci_times_record`, four reruns) against `ci_times_main` before, and one green `nightly.yml` run; tables in the pull request.
