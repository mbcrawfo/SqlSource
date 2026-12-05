# Workflows

The GitHub Actions workflows of the repository.  [`CONTRIBUTING.md`](../../CONTRIBUTING.md) says when a contributor meets them; [`AGENTS.md`](../AGENTS.md) holds the rules of changing them.  [`docs/publishing.md`](../../docs/publishing.md) covers versioning and releasing.

## The workflows

| Workflow | Runs on | Does |
|----|----|----|
| `ci.yml` | Pull requests to `main` or an `integration/*` branch, pushes to them | Calls `build.yml` and ends with the `ci` job |
| `build.yml` | Called by `ci.yml` and `publish.yml` | Nine jobs that start at once and need none of the others: `checks`, the Docker-only checks, then the lint, format check and tests of the sqlfluff templater with uv, its tests on the lowest sqlfluff it allows, which `pre-commit-validation.sh` does not run, and the build of its wheel and sdist, then the docfx build of the manual by `tools/build-site.sh`; `format`, the two halves of `format.sh --check`, `style` with `csharpier` and `analyzers`, in a step each; `package`, `dotnet pack` of the two packages with the three package checks and a `Release` build of the whole solution; the `test` matrix, whose two legs each build in `Release` and test with coverage one group of projects on a runner of its own, `tests/SqlSource.Tests`, and `tests/SqlSource.Tool.Tests` with `tests/SqlSource.Repository.Tests`; and the `test-database` matrix, one leg per engine, which builds the engine's projects once, tests them with coverage on the default image, then tests the first of them, `tests/DatabaseTests/Postgres`, `tests/DatabaseTests/SqlServer`, `tests/DatabaseTests/MySql` or `tests/DatabaseTests/MariaDb`, again on the floor image, PostgreSQL 14, SQL Server 2017, MySQL 8.4 or MariaDB 10.11, without coverage.  Then `coverage`, the one job that waits for others, merges the coverage of the legs of both matrices into one report.  `tests/SqlSource.Tests.RoslynFloor` is built but its tests run only in `nightly.yml` |
| `publish.yml` | `v*` tags, manual runs on `main` | Calls `build.yml`, pushes the two packages to nuget.org and the templater's wheel and sdist to PyPI, and for a tag creates a GitHub release with all four attached, its notes generated from the pull requests but for those labelled `unreleased-engines`, which `.github/release.yml` leaves out, and calls `docs.yml` |
| `docs.yml` | Manual runs, called by `publish.yml` for a tag | Builds the manual, `site/`, with `tools/build-site.sh` and deploys it to GitHub Pages, at `https://mbcrawfo.github.io/SqlSource/` |
| `coverage-comment.yml` | A successful `ci.yml` run for a pull request | Posts the coverage report as a comment on the pull request, or updates the comment it posted before |
| `nightly.yml` | Every night, manual runs, pull requests that change the file | Eight jobs: `test`, which restores, builds in `Release` and runs the tests of every project but `tests/DatabaseTests/Postgres`, `tests/DatabaseTests/Postgres.Npgsql8`, `tests/DatabaseTests/SqlServer`, `tests/DatabaseTests/SqlServer.SqlClient61`, `tests/DatabaseTests/MySql`, `tests/DatabaseTests/MariaDb`, `tests/DatabaseTests/QueryMethodAllocation`, `tests/DatabaseTests/Postgres.SyncAsync` and `tests/DatabaseTests/SqlServer.SyncAsync` on `windows-latest` and `macos-latest`, and `packages`, which packs both packages there and runs the three package checks and the tests of the templater; and on `ubuntu-latest`, `roslyn-and-sqlfluff`, the tests of `tests/SqlSource.Tests.RoslynFloor` and the tests of the templater on the newest sqlfluff 4.x, and one job per engine, `test-postgres` and `test-sqlserver`, which runs `tests/DatabaseTests/Postgres` on PostgreSQL 15, 16 and 17, or `tests/DatabaseTests/SqlServer` on SQL Server 2019 and 2022, then that engine's allocation tests of `tests/DatabaseTests/QueryMethodAllocation`, alone and without coverage, and its comparisons of each synchronous method with its asynchronous twin, `tests/DatabaseTests/Postgres.SyncAsync` or `tests/DatabaseTests/SqlServer.SyncAsync`, on the default image, each in steps of its own, and `test-mariadb`, which runs `tests/DatabaseTests/MariaDb` on MariaDB 11.4 and 11.8, each in a step of its own.  MySQL has no line between its floor and its default, and so no job |

## The test images

Each leg of the `test-database` matrix of `build.yml` names its floor image once, as `floor-image` of its row, with the project that runs on it, `floor-project`, and the variable that tells the tests the image, `floor-variable`; the default image is the one `tools/pull-test-images.sh` reads.  The jobs `test-postgres`, `test-sqlserver` and `test-mariadb` of `nightly.yml` each name their images once, in the job's `env`, as `POSTGRES_15_IMAGE`, `SQLSERVER_2019_IMAGE` or `MARIADB_11_4_IMAGE`, and run each image in steps of their own.  Each of these jobs has one step "Pull test images", after the build and before the first step that runs a test, which runs `tools/pull-test-images.sh` with its engine, for the default image, and its other images: the log shows the seconds of each pull, so that the time of a pull is apart from the time of a test.  The pull does not run in the background during the build: tried that way, it saved no time, because it slowed the build by about as long as it took.

A pull has a limit, `timeout-minutes: 2` in `build.yml` and 3 in the nightly's engine jobs, which pull three or four images, and `continue-on-error: true`.  A pull is a step and no check: of 120 pull steps of green runs of `main`, the slowest that did not stall took 39 seconds, and the stalls ran from two to eleven minutes.  A pull cut at its limit fails its step alone, with an error annotation on the run, and the job goes on and stays green: the tests pull the rest of an image when its container starts, and `docker build` of the PostGIS image pulls its base, keeping the layers the cut pull finished.  That second pull has no limit of its own.  If it fails, the tests of its collection fail; if it stalls, the job's timeout cancels it.  Either way the run is red, so nothing passes that should not.

Each job that runs a PostGIS test, the PostgreSQL leg of `test-database` of `build.yml` and `test-postgres` of `nightly.yml`, builds the PostGIS image on each image its tests run, in a step of its own before them, "Build PostGIS image", with the action `.github/actions/postgis-image`, and only then runs them.  The action loads the image from the Actions cache, under a key of the image's name, which holds the postgres tag, the PostGIS package and the hash of the Dockerfile; on a miss, or when the cached image fails to load, it builds it with [`tools/build-postgis-image.sh`](../../tools/README.md#building-the-postgis-image) and saves it to the cache at once, so a job whose tests fail still caches it.  A key that is hit is never built again, so `test-postgres` passes `use-cache: false` and builds the image every night, and a Dockerfile that stops building against PostgreSQL's package sources still fails a run within a day.  A build that fails, as an `apt-get` that cannot reach PostgreSQL's package sources does, fails that step, with Docker's whole output in its log, and the tests on that image do not run; the tests find the image the step built and build nothing.  The action gives the image's ID, from `tools/build-postgis-image.sh --id`, as its output `image-id`, and a step after the tests on that image, "Check the tests built no PostGIS image", runs `--unchanged` on it whenever the build step succeeded, so that a job whose tests built the image again, which would hide a failed build in their errors once more, fails.  It is an output and no variable of the job, since a job builds the image on several postgres images.

## Artifacts

Each run of `build.yml` uploads three artifacts that are read after it: `packages`, the two `.nupkg` files, from the `package` job, `templater`, the templater's wheel and sdist, built with the version of `tools/templater-version.sh`, from the `checks` job, and `coverage`, from the `coverage` job, the HTML, Cobertura and markdown reports.  It also uploads one intermediate artifact per leg of the `test` and `test-database` matrices, `cobertura-<leg>`, the Cobertura files of its projects on the default image, whatever their tests' result, uploaded before any floor step, and the `coverage` job, which runs unless the run was cancelled, downloads every `cobertura-*` artifact and merges them with ReportGenerator into the report.  Each step of `build.yml` and `nightly.yml` that starts SQL Server containers sets `SQLSOURCE_TESTS_SQLSERVER_CRASHES` to a folder of its own, `artifacts/sqlserver-crashes/<key>`, where the tests save the containers that crashed at their start, and the step "Upload SQL Server crashes" after it uploads that folder as `sqlserver-crash-<key>`, only when it holds one, and keeps it 30 days.  The keys are `sqlserver` and `floor` in `build.yml`, and `2019`, `2022`, `allocation` and `sync-async` in `nightly.yml` ([how to read it](../../docs/tech-debt/TD-0072-sql-server-2025-container-crashes-at-start-in-ci.md#reading-a-crash)).  The run's job summary also holds the coverage summary and, for each test project a step ran, its counts and its failed and skipped tests.  It lists no passed tests: a step's summary holds 1 MiB, the reporter cuts its output there, and GitHub then shows little or none of that step's summary.  The passed tests of the solution alone are past the limit.

This leaves a limitation of the reporter, which has no option to shorten or cap what it lists: each failed test is listed with its message and stack trace, about 3 KB, so a step where some hundreds of tests fail, as when a project's container does not start, passes 1 MiB again and its summary is lost.  The step's log still holds every failure.

## Continuous integration

The `ci` job succeeds only when every other job in `ci.yml` succeeded or was skipped.  It is the one status check that the `PR Required` ruleset requires.

`coverage-comment.yml` always runs the version on `main`, never the one a pull request changes.  A change to it takes effect, and can first be tried, after it is merged.  A manual run of `publish.yml` on a branch runs the file but skips every job, because its `build` job runs only for a tag or `main`.  A manual run of `docs.yml` builds the branch it is started on, but the `github-pages` environment deploys from `main` and `v*` tags alone, so from any other branch it fails at the deploy.

## Nightly

`ci.yml` runs on Linux alone.  The `roslyn-and-sqlfluff` job of `nightly.yml` runs the tests of `tests/SqlSource.Tests.RoslynFloor` on Linux, which `build.yml` builds but does not test: they are the driver tests of `tests/SqlSource.Tests/Generator/`, which `build.yml` runs on the current Roslyn.  Then it runs the templater's tests on the newest sqlfluff 4.x, whatever its `uv.lock` holds, so that a release that breaks the templater fails a night's run first; `build.yml` runs them on the lowest it allows.  `nightly.yml` is what runs the tests on Windows and macOS, where paths, quoting, exit codes and the kill of a process differ, and what runs the container tests on the supported database majors that `build.yml` does not: PostgreSQL 15, 16 and 17 and SQL Server 2019 and 2022, on Linux, each in steps of its own in the engine's job, `test-postgres` or `test-sqlserver`.  `build.yml` tests each engine's floor and default, so that the two workflows together test every supported major; [`AGENTS.md`](../AGENTS.md) holds the rule that keeps them so.  The same two jobs are the only place that runs the allocation tests of `tests/DatabaseTests/QueryMethodAllocation`: the step "Allocation tests" of each runs one engine's, on the default image, alone and without coverage, which allocates in the process they measure, and a red one says a generated method may allocate more than a hand-written one ([how to read it](../../tests/DatabaseTests/QueryMethodAllocation/README.md)).  They are also the only place that runs `tests/DatabaseTests/Postgres.SyncAsync` and `tests/DatabaseTests/SqlServer.SyncAsync`: the step "Sync and async methods" of each runs one engine's comparisons of each synchronous method with its asynchronous twin, on the default image, and a red one says a synchronous method may behave otherwise than its twin (how to read it: [PostgreSQL](../../tests/DatabaseTests/Postgres.SyncAsync/README.md), [SQL Server](../../tests/DatabaseTests/SqlServer.SyncAsync/README.md)).  Its `packages` job packs both packages on Windows and macOS and runs `tools/check-package.sh`, `tools/check-package-install.sh` and `tools/check-tool-install.sh` on them, as the `package` job of `build.yml` does on Linux, and the templater's tests, under Git's bash on Windows, so that what a user installs is tried on the systems development does not run on every day.  Its Windows and macOS `test` job runs no check that needs Docker, none of `tests/DatabaseTests/Postgres`, `tests/DatabaseTests/Postgres.Npgsql8`, `tests/DatabaseTests/SqlServer`, `tests/DatabaseTests/SqlServer.SqlClient61`, `tests/DatabaseTests/QueryMethodAllocation`, `tests/DatabaseTests/Postgres.SyncAsync` and `tests/DatabaseTests/SqlServer.SyncAsync`, whose containers its runners cannot start.  The workflow is no required check: a failure is mended in a pull request of its own.  To try a branch on both systems and every database major before it is merged, start the workflow by hand:

```bash
gh workflow run nightly.yml --ref <branch>
```

GitHub sends the result of a scheduled run to whoever last changed the schedule, and turns the schedule of a public repository off after 60 days without activity in the repository; it is turned on again on the workflow's page under Actions.

## How many jobs start

Each of `build.yml` and `nightly.yml` starts at most ten jobs together, counting each leg of a matrix: `build.yml` starts nine, and `nightly.yml` eight: the account runs twenty at once, and a pull request's run and the nightly run may run together.  `CiTestProjectsTests` of `tests/SqlSource.Repository.Tests` counts them and fails past ten.  So a check of a minute or two joins `checks`, and an engine's runs share its job: its leg of `test-database` runs the default image and then the floor, and its nightly job each image between them and its nightly projects, in steps of their own.

## Timing the runs

A pull request's run is judged by its mean on `main`, not by one run: the generator's leg took from 393 to 772 seconds on unchanged code.  A reading is one attempt of one run; readings gather in a file, and a table gives each job and the run, `(run)`, its count, mean and worst in seconds.  These functions take the readings with `gh`:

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

- **Before and after a change** to what CI runs: `ci_times_main before.tsv ci.yml push "<$merged"` and `ci_times_main after.tsv ci.yml push ">=$merged"`, where `$merged` is the time of the merge, then `ci_times_table` of each.  With ten runs a side, a change of under about 100 seconds in the generator leg's mean is noise.
- **A pull request's own run**: `ci_times_record` of its green run, then `ci_times_table`.  To take more readings of the same commit, `gh run rerun <id>` and, when the attempt is green, `ci_times_record` again: a rerun keeps the run's id, so only the attempt tells the readings apart.
- **`nightly.yml`** is read on `main` alone: `ci_times_main` with `nightly.yml` and `schedule`.
- The marks a mean is read against: a database job's mean past 12 minutes, the generator leg's past 14, or the run's past 17.  A single run past 20 minutes is no breach.  A job's `timeout-minutes` only stops a hang.
