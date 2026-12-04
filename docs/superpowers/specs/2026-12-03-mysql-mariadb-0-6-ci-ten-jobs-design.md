# 0-6 - CI: at most ten jobs at once

Part of the [MySQL and MariaDB epic](2026-12-03-mysql-mariadb-epic-design.md), phase 0.  **Needs:** 0-5.  **Closes:** no audit id; the audit's "CI today".

## Goal

`build.yml` and `nightly.yml` each start seven jobs together, with room for the two that the family adds to each and one to spare: 1-3b adds both legs of `build.yml` and MariaDB's job of `nightly.yml`, and 5-10a MySQL's job of `nightly.yml`.  Every test and check that runs today still runs, in a step that runs whatever happened before it, and the mean run stays well under the target of 20 minutes.  Four engines in today's layout would start 16 jobs in `build.yml` and 21 in `nightly.yml`, and the account runs 20 at once.

## Today

- **`build.yml`** starts 12 jobs: `lint`, `templater`, `site`, `format-style`, `format-analyzers`, the four legs of `test`, `test-postgres-floor`, `test-sqlserver-floor` and `package`.  `coverage` needs `test` and downloads `cobertura-*`.  Every leg of `test` carries the Docker steps, gated by `matrix.docker` and `matrix.postgis`.  A floor job builds its project again and names its image in its `env`.  `tests/SqlSource.Repository.Tests` rides with the `sqlserver` leg.
- **`nightly.yml`** starts 15: `test` and `packages` on two systems, `roslyn-floor`, `templater-newest-sqlfluff`, the matrices `test-postgres` (three images) and `test-sqlserver` (two), and the two `allocation-` and two `sync-async-` jobs.
- The workflow's `SQLSOURCE_TESTS_SQLSERVER_CRASHES` names one folder, which each job that starts SQL Server containers uploads as `sqlserver-crash-<leg or job>`.
- Three tests read the workflows as text: `CiTestProjectsTests`, `SupportedVersionsTests` and `SqlServerStartTests.Workflow_SqlServerCrashes_SetsTheVariableAndUploadsItsFolder`.

## Design

### One rule for a merged job's steps

In every job this unit writes (`checks`, `format`, `test-database` and the three Linux jobs of the nightly), each step after the checkout has `if: ${{ !cancelled() }}`, with `&& steps.<id>.outcome == 'success'` for each earlier step whose product it needs.  No step but a pull of images has `continue-on-error`, and a step that loops over projects collects `status` as today, so the job fails when any check or test did.  Below, "needs X" is that clause.  `package`, `test` and the Windows and macOS jobs keep their conditions.

### `build.yml`: seven jobs, then `coverage`

| Job id | Display name | Timeout | NuGet cache key | Uploads |
|----|----|----|----|----|
| `checks` | Lint, templater and site | 15 | `dotnet-tools.json`; uv on `uv.lock` | `templater` |
| `format` | Format check | 20 | `**/packages.lock.json`, `dotnet-tools.json` | |
| `package` | unchanged | 20 | `**/packages.lock.json` | `packages` |
| `test`: `generator`, `tool` | Test the generator, Test the tool | 25 | the leg's lock files | `cobertura-<key>` |
| `test-database`: `postgres`, `sqlserver` | Test on PostgreSQL, Test on SQL Server | 25 | the leg's lock files | `cobertura-<key>`, crashes |

- **`checks`**, in order: the five lint steps; `Set up uv`, `Install Python`, the templater's `Lint`, `Check formatting`, `Test`, `Test on the oldest sqlfluff`, `Build`, and its upload, which needs `Build`; `Set up .NET`, `Restore tools`, which needs it, and `Build the site`, which needs the restore.  The templater's steps each set `working-directory`.
- **`format`**: `Set up .NET`, `Restore tools`, then `./format.sh --check style csharpier` and `./format.sh --check analyzers` as two steps, so each half's time shows.
- **`test`** loses its Docker steps.  The `tool` leg takes `tests/SqlSource.Repository.Tests` and its lock file: neither needs a container, and a database leg then holds an engine's projects alone, so 1-3b adds a leg as a row.
- **`test-database`** is a matrix of its own, not more conditions on `test`.  A row is `key` (the engine's name in `tools/test-scopes.txt`), `name`, `projects`, `lock-files`, `floor-project` (the first of `projects`), `floor-image` (the literal tag), `floor-variable`, and `postgis` or `crashes` where true:

  | `key` | `projects`, under `tests/DatabaseTests/` | `floor-image` | `floor-variable` |
  |----|----|----|----|
  | `postgres` | `Postgres`, `Postgres.Npgsql8` | `postgres:14.24` | `SQLSOURCE_TESTS_POSTGRES_IMAGE` |
  | `sqlserver` | `SqlServer`, `SqlServer.SqlClient61` | `mcr.microsoft.com/mssql/server:2017-CU31-GDR19-ubuntu-18.04` | `SQLSOURCE_TESTS_SQLSERVER_IMAGE` |

  Its steps, each after `Build` needing it:
  1. `Check out`, `Set up .NET`, `Build` (id `build`), the loop over `projects`: one build for both images.
  2. `Pull test images`: `tools/pull-test-images.sh "$ENGINE" "$FLOOR_IMAGE"`, the leg's `key` and its floor, which pulls the engine's default and the floor and no other engine's, under [the pull's limit](#a-pull-has-a-limit).
  3. `Build PostGIS image` (id `postgis`), when `matrix.postgis`.
  4. `Test on the default image`: today's loop with coverage, skipped when `postgis` failed.
  5. `Check the tests built no PostGIS image`, when `postgis` succeeded.
  6. `Upload SQL Server crashes`, when `matrix.crashes`, then `Upload Cobertura files`: before the floor runs, so a floor step that hangs loses no coverage.
  7. `Build PostGIS image on the floor image` (id `postgis-floor`), with `postgres-image`.
  8. `Test on the floor image`: `export "$FLOOR_VARIABLE=$FLOOR_IMAGE"`, then `dotnet test --project "$FLOOR_PROJECT" --no-build`, without coverage; skipped when `postgis-floor` failed, never because step 4 failed.
  9. `Check the tests built no PostGIS image on the floor image`, then `Upload SQL Server crashes of the floor image`.
- **`coverage`** has `needs: [test, test-database]` and is otherwise unchanged: the artifacts keep their names, so `pattern: cobertura-*` finds the same four.
- `package` is not folded into `checks`: the count is seven without the fold.

**A timeout guards against a hang and nothing else.**  The owner ruled on 2026-12-04 that the 20 minutes are a target, judged on the mean of `main`'s runs: one slow run may pass 20 minutes and succeed.  So each timeout is well above anything a healthy run does, by the worsts [below](#expected-times-of-buildyml):

| Job | Timeout | Why |
|----|----|----|
| `checks` | 15 | Six times its worst of 140 seconds; today's three jobs have 10 each |
| `format` | 20 | Over twice its worst of 500; today's halves have 15 each |
| `package` | 20 | Today's, four times its worst of 281 |
| `test` | 25 | Up from 20: the generator leg's worst is 772 and it is the leg that grows, to a mean of 14 minutes before the owner hears |
| `test-database` | 25 | About twice its worst with a stall, 770 |
| `coverage` | 10 | Today's |

What holds the target is [the measure](#the-measure), not a timeout.  The nightly's jobs have the timeouts of their own rows below: 45, 30, 25, 30 and 75 minutes.

### `nightly.yml`: seven jobs

| Job id | Holds | Timeout | Expected |
|----|----|----|----|
| `test`, `packages` (Windows, macOS) | unchanged | 45, 30 | 28 to 31 min; 2 to 3 min |
| `roslyn-and-sqlfluff` | today's `roslyn-floor` steps, then `Set up uv`, `Install Python` and the newest-sqlfluff `Test` | 25 | 8 to 12 min |
| `test-postgres` | below | 30 | about 10.5 min |
| `test-sqlserver` | below | 75 | 19 to 26 min |

The engine jobs are written out and share no matrix: engines differ in how many in-between images they have (three, two, and none for MySQL), and each image gets steps of its own, with its own time, summary and crash artifact.  Each job names its in-between images once, in its `env`: `POSTGRES_15_IMAGE: postgres:15.19`, `POSTGRES_16_IMAGE`, `POSTGRES_17_IMAGE`; `SQLSERVER_2019_IMAGE`, `SQLSERVER_2022_IMAGE`.

- **Both**: `Check out`; `Set up .NET`, keyed on the lock files of the engine's describer project, `tests/DatabaseTests/QueryMethodAllocation` and its `SyncAsync` project; `Build` (id `build`), a loop over the three; `Pull test images`, `tools/pull-test-images.sh` with the engine and each in-between image, under the pull's limit at 3 minutes.  Every later step needs `build`.
- **`test-postgres`** then, for 15, 16 and 17: `Build PostGIS image on PostgreSQL <n>` (`use-cache: false`), `Test on PostgreSQL <n>` and its check.  Then `Allocation tests`; `Build PostGIS image on the default image`, `Sync and async methods` and its check.
- **`test-sqlserver`** then: `Test on SQL Server 2019`, `Test on SQL Server 2022`, `Allocation tests`, `Sync and async methods`, each followed by its crash upload.

The `dotnet test` commands are today's.  The allocation tests still run alone and without coverage: nothing else runs during their step.  The expected times are sums of the step times of the nightly runs of 2026-11-30, 12-02 and 12-03, with one build of three projects in place of several.

### The PostGIS action

A job now calls `.github/actions/postgis-image` up to four times, so the action gains the output `image-id` and stops writing `POSTGIS_IMAGE_ID` to `GITHUB_ENV`, which the next call would overwrite.  Each check step reads the output of its own build step.

### Crash artifacts of TD-0072

The six artifact names stay as they are (`sqlserver-crash-sqlserver` and `-floor`; `-2019`, `-2022`, `-allocation` and `-sync-async`), so TD-0072's count goes on unbroken.  What changes is that an artifact is a step's:

- The workflow-level `SQLSOURCE_TESTS_SQLSERVER_CRASHES` goes.  Each step that starts SQL Server containers sets it in its own `env` to `${{ github.workspace }}/artifacts/sqlserver-crashes/<key>`, and the upload step after it has that text as its `path` and `sqlserver-crash-<key>` as its `name`.
- The keys are `${{ matrix.key }}` and `floor` in `build.yml`, and `2019`, `2022`, `allocation` and `sync-async` in `nightly.yml`.  An upload step's name starts with `Upload SQL Server crashes`.

Rejected: one upload at the job's end, which names no step.

### A pull has a limit

Every step that pulls images has `timeout-minutes: 2`, 3 in the nightly's engine jobs, which pull three or four, and `continue-on-error: true`.

- **Why 2.**  Of the 120 pull steps of the last 30 green runs of `main`, half took 15 seconds or less, 95 in 100 took 22 or less, and the slowest that did not stall took 39; a step here pulls two images.  Two of them stalled, for 123 and 346 seconds, and pull requests' runs show stalls of 258 and 643.  The three whose step was read each pulled SQL Server's image.  Each is cut at 120.
- **Why the job goes on, and green.**  A pull is a step and no check.  The harness names no pull policy (`PostgresContainer` and `SqlServerContainer` build `new PostgreSqlBuilder(image)` and `new MsSqlBuilder(image)` and nothing sets `WithImagePullPolicy`), so Testcontainers pulls an image that is missing when the container starts, and `docker build` of the PostGIS image pulls its base.  The layers a cut pull finished are kept.  So the tests after a cut pull run and pull the rest, in their own step.
- **The second pull has no limit.**  It runs inside the test step.  If it fails, the fixture's start throws, the tests of its collection fail and the job is red; if it stalls, the job's own timeout cancels it, 25 minutes in `build.yml`.  Nothing passes that should not, but [the run is red](#risks-and-checks-first).
- The cut step shows as failed, with a warning on the run, so a stall is still seen.

### Expected times of `build.yml`

Seconds, from the last 30 green runs of `main` by pushes, up to run 47255483913, read by [the measure](#the-measure) and by step.  **Mean** is the sum of the parts' means.  **Worst** is the sum of the parts' worsts with no stalled pull, a run nobody has seen.  **Stall** is that with one pull cut at its limit and pulled again by the tests in 40.

| Job | Mean | Worst | Stall | Parts |
|----|----|----|----|----|
| `checks` | 100 | 140 | | `lint` 34/40, `site` 30/46, `templater` 45/54, less two setups |
| `format` | 370 | 500 | | 225/287 and 170/236, less one setup of 25 |
| `package` | 205 | 281 | | unchanged |
| `test (generator)` | 567 | 772 | | unchanged; least 393, deviation 115 |
| `test (tool)` | 387 | 450 | | 372/435 plus `SqlSource.Repository.Tests`, 15 |
| `test-database (postgres)` | 350 | 460 | 580 | build 98/137, two pulls 10/22, PostGIS 13/19, tests 104/136 and 93/110, the rest 30 |
| `test-database (sqlserver)` | 520 | 670 | 770 | build 123/166, two pulls 30/60, tests 190/234 and 144/171, the rest 30 |

- A run is its longest job, `coverage` (35, worst 49) and the gate (5).  Its mean is about 11 minutes, since the generator leg and SQL Server's job each lead some runs, against 10.4 today (624, from 439 to 815).  Its worst is under 14 minutes, set by the generator leg at 772.
- **Without the pull's limit** the same jobs would have run to about 1,170 seconds for SQL Server (a typical 530 and the 643-second stall) and past 20 minutes with `coverage`.  The 906 seconds of run 47010630624 were PostgreSQL's leg waiting 643 seconds for SQL Server's image, which that leg no longer pulls.

### The measure

One measure is used by this unit and by every later one, and it is what the outline's thresholds are read against: a database job's mean past 12 minutes, the generator leg's past 14.  A reading is one attempt of one run; readings gather in a file, and a table gives each job and the run its count, mean and worst in seconds:

```bash
# ci_times_record <file> <run id> [attempt]: appends a reading, of the run's latest attempt or of the one named.
ci_times_record() {
    local file="$1" run="$2" attempt="${3:-}"
    [[ -n $attempt ]] || attempt="$(gh api "repos/{owner}/{repo}/actions/runs/$run" --jq .run_attempt)"
    {
        gh api "repos/{owner}/{repo}/actions/runs/$run/attempts/$attempt/jobs?per_page=100" \
            --jq ".jobs[] | [\"$run.$attempt\", .name, ((.completed_at | fromdate) - (.started_at | fromdate))] | @tsv"
        gh api "repos/{owner}/{repo}/actions/runs/$run/attempts/$attempt" \
            --jq "[\"$run.$attempt\", \"(run)\", ((.updated_at | fromdate) - (.run_started_at | fromdate))] | @tsv"
    } >>"$file"
}

# ci_times_main <file> <workflow> <event> <created>: records each green run of main the filter finds, ten at most.
ci_times_main() {
    local file="$1" run
    gh run list --workflow "$2" --branch main --event "$3" --status success --created "$4" --limit 10 \
        --json databaseId --jq '.[].databaseId' |
        while read -r run; do ci_times_record "$file" "$run"; done
}

# ci_times_table <file>: each reading counted once, however often it was recorded.
ci_times_table() {
    sort -u "$1" | awk -F'\t' '{ n[$2]++; s[$2] += $3; if ($3 > w[$2]) w[$2] = $3 }
        END { for (j in n) printf "%s\t%d\t%.0f\t%d\n", j, n[j], s[j] / n[j], w[j] }' | sort
}
```

They were run on 2026-12-04: ten runs of `main` before a time gave `(run)` 627 and 815, a reading recorded twice counted once, and attempts 1 and 3 of run 43515985965 came back as two readings.

- **Every unit, before its merge**, gives the times of its one green run, `ci_times_record` of it and `ci_times_table`.  It does not wait for more: the target is judged on `main`, and one run shows no change of a mean, since the generator leg ranged from 393 to 772 seconds on unchanged code.
- **"After" is read on `main`**, by the implementation manager when it reads the nightly, and no unit waits for it: `ci_times_main before.tsv ci.yml push "<$merged"` against `ci_times_main after.tsv ci.yml push ">=$merged"`, where `$merged` is the time of the unit's merge.  **This is what holds the target.**  When the mean of a database job passes 12 minutes, the generator leg's passes 14, or the mean `(run)` passes 17, the manager files it for the owner before it opens another gate.  The worst is given beside each mean and judged by nobody: a single run past 20 minutes is no breach.  With ten runs each side, a change of under about 100 seconds in the generator leg's mean is noise (twice 115 times the root of 1/10 + 1/10).
- **Three units hold for five readings before their merge**, because CI's shape is their subject: this one, 1-3b and 3-9.  Each records its first green run, then four times runs `gh run rerun <id>` and, when the attempt is green, `ci_times_record` again.  A rerun keeps its run's id, so only the attempt tells the readings apart, which is why the functions read `attempts/<n>` and append.  That is about an hour of the merge slot, three times in the epic.  The pull request gives that table beside `ci_times_main`'s "before".
- **The nightly's exception.**  `nightly.yml` is read on `main` alone: `ci_times_main` with `nightly.yml` and `schedule`, the ten runs before the merge against the next three nights after it.  Before its merge, this unit gives one green run of the pull request, which runs the nightly because it changes the file; 1-3b does the same.

## Tests

- **`CiTestProjectsTests`** holds without a change: `Unrun` reads every line of a workflow that is no comment, so a project named in a matrix row or a loop is run, and no project moves between the workflows.  It gains `StartingJobs_OfEachWorkflow_AreAtMostTen`, over a helper `StartingJobs(string workflow)`: a job is a line of two spaces, an id and a colon under `jobs:`; one whose block has a `needs:` line of four spaces is not counted; one with a `matrix:` counts the list items under its `include:` or `os:`; any other counts one.  The fact asserts `ShouldBeLessThanOrEqualTo(10)` for each workflow and no exact count, so the two jobs that 1-3b adds to each do not change it; only the facts on made-up text, which pin the reading, hold exact counts.
- **`SupportedVersionsTests`** reads an image that a workflow names by one rule for both files: a line `<key>: <tag>` whose key ends in `image`, ignoring case, and whose value is a literal tag of the engine's repository.  That finds `floor-image: postgres:14.24` and `POSTGRES_15_IMAGE: postgres:15.19`, and not `postgres-image: ${{ env.POSTGRES_15_IMAGE }}` or a comment.  One pattern for each engine, applied to both workflows, replaces `NightlyPostgresPattern`, `NightlySqlServerPattern` and `SqlServerFloorPattern`, so PostgreSQL's majors gain the floor that `build.yml` names.  `Reading_OfTheTableAndTheSources_FindsEveryCellAndImage` holds one image of each engine in `build.yml`, and a new fact on made-up lines pins the rule.
- **`SqlServerStartTests`**: `Workflow_SqlServerCrashes_SetsEachStepsFolderAndUploadsIt` replaces the fact, with the rows `build.yml`, 2 and `nightly.yml`, 4.  In a workflow, the values of the lines `SQLSOURCE_TESTS_SQLSERVER_CRASHES:` are distinct and each `${{ github.workspace }}/artifacts/sqlserver-crashes/<key>`; the `path:` values of the steps whose name starts with `Upload SQL Server crashes` are the same set; each such step's artifact name is `sqlserver-crash-` and its path's key; and the count is the row's.
- **Unchanged**: no file under `src/` and no script changes, so the golden files, the recorded fixtures and the sidecars are byte-identical.
- **Done when**: the pull request gives the tables of [the measure](#the-measure), five readings of `ci.yml` against the ten before and one green run of `nightly.yml`, and the count of jobs that start together.

## Documents

- The comments at the head of both workflows and of each job.
- `.github/workflows/README.md`: both workflows' rows, "The test images" with the pull's limit, "Artifacts" and "Nightly", and a new section "Timing the runs" that holds the measure's commands, so that later units find them.
- `.github/AGENTS.md`: the steps the script has no counterpart for; a Docker-only check goes among the lint steps of `checks`; `coverage` needs both test matrices; a test project is named by a leg of `test` or `test-database`; the allocation and sync-async steps and the in-between images of `test-postgres` and `test-sqlserver`; the crash rule, per step; the action's output.  It gains the rule that a workflow starts at most ten jobs together, which `CiTestProjectsTests` holds.  The file is 6,049 bytes and ends at 6,650 or less, so that it keeps its room (0-7b).
- `tools/AGENTS.md` and `tools/README.md`, where they name a job that goes or the callers of the two image scripts.
- `tests/README.md`, `tests/AGENTS.md`, `tests/DatabaseTests/README.md`, and the READMEs and `AGENTS.md` files of `QueryMethodAllocation`, `Postgres.SyncAsync` and `SqlServer.SyncAsync`, which name the four nightly jobs.
- `docs/tech-debt/TD-0072-sql-server-2025-container-crashes-at-start-in-ci.md`, "Reading a crash".
- `docs/architecture/templater.md` and the head of `src/sqlfluff-templater-sqlsource/tests/test_sqlfluff_end_to_end.py`, which name the `lint` job.
- `ci.yml`, `publish.yml` and `coverage-comment.yml` do not change, since `packages`, `templater` and `coverage` keep their names.

## Out of scope

- The legs and nightly jobs of MySQL and MariaDB: 1-3b, and 5-10a and 5-10b for their nightly projects.
- The registry of images, and the test that holds a workflow's tags equal to it: 0-7a.
- The scopes, and `pull-test-images.sh` itself: 0-5.

## Left to the plan

- The ids of steps not given here, and the wording of comments and step names.
- The order of the commits, as long as each passes `tools/actionlint.sh` and the tests.

## Risks and checks first

- **0-5's `pull-test-images.sh`.**  This spec uses it as 0-5's design gives it, `[engine ...] [image ...]`, where an engine named pulls that engine's default alone.  If it merged otherwise, the pull steps follow what merged.
- **Disk.**  The nightly's `test-sqlserver` holds three SQL Server images, and `test-postgres` four `postgres` images with their PostGIS builds.  Read `df` in the first run; if a runner fills, each in-between image is removed after its last step.
- **The nightly's expected times** above are sums of means of three runs, not worsts, and its timeouts are several times them.
- **A cut step.**  Confirm on the branch, with a limit of seconds on a trial step, that a step that times out counts as failed and not as cancelled, so that `continue-on-error` holds and `!cancelled()` stays true after it.  If it counts as cancelled, the pull moves into the script: `timeout 120` around each `docker pull`, its failure reported and not returned.
- **Queueing is not this unit's.**  The ruleset of `main` requires a branch to be up to date (`strict_required_status_checks_policy: true`), so each merge makes every open pull request stale, and its update runs its jobs again.  Three open pull requests and the push after a merge are 36 jobs, at nine a run, against the account's 20, and runs then queue.  The limit of ten is of one run.  Queueing behind other runs is the manager's to hold, by landing one pull request at a time, and the measure's `(run)` shows it, since it counts from the run's start.
- **A second stall still reddens a run.**  The pull's limit removes the common stall, the one in the pull step, and not every one: a cut pull is pulled again inside the test step with no limit of its own, and a stall there runs to the job's timeout, which is the backstop, and fails the run.  At the 4 stalls in 120 pulls seen, two in one job are about one run in a thousand.
- **The target.**  Nothing stops a run at 20 minutes; the measure on `main` holds the mean.  For this unit, whose five readings come before its merge, a `test-database` job whose mean is past 12 minutes, or a mean `(run)` past 17, goes to the owner before the merge.
