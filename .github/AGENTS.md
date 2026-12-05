# AGENTS.md - .github

[`workflows/README.md`](workflows/README.md) says what each workflow runs, when, and what it uploads.

## Actions

- **Pin every action to a full commit SHA**, with the version in a trailing comment: `uses: actions/checkout@<40-character sha> # v7.0.1`.  Never use a tag or a branch as the ref.
- **When adding an action, pin its latest release.**  Look it up; do not copy a SHA from another repository or from memory:

  ```bash
  gh api repos/<owner>/<repo>/releases/latest --jq .tag_name
  ```

  ```bash
  gh api repos/<owner>/<repo>/commits/<tag> --jq .sha
  ```

- When changing a pin, change the SHA and the version comment together, everywhere the action is used.

## Workflows

- **The check steps in `workflows/build.yml` mirror `pre-commit-validation.sh`.**  A check added to or removed from one is added to or removed from the other in the same commit.  The steps of the `test-database` matrix that pull images, build or check the PostGIS image, or test on the floor image are the ones the script has no counterpart for.
  - The step `Test on the oldest sqlfluff` of the `checks` job is another: CI alone runs the templater's tests on its floor.
- **The templater's sqlfluff floor, 4.5.0, and its pytest pin, 9.2.0, are written in `src/sqlfluff-templater-sqlsource/pyproject.toml`, `workflows/build.yml`, `workflows/nightly.yml` and the templater's `AGENTS.md`**, and change in all of them together; `nightly.yml` holds the pytest pin alone, and `site/guides/sqlfluff.md` the floor alone.
- CI runs every check on every change; the skips of a plain script run are local, so a trigger added to the script is no change to the workflow.
- **A workflow starts at most ten jobs together**, each leg of a matrix counted; `CiTestProjectsTests` fails past ten.  So jobs merge: in `checks`, `format`, `test-database` and the nightly's Linux jobs, each step after the checkout has `if: ${{ !cancelled() }}` and the outcome of each earlier step it needs; only a pull of images has `continue-on-error`, and a limit.
- A check that needs only Docker goes among the lint steps of the `checks` job.  One that needs the .NET SDK goes in the job whose build it shares, or in a job of its own when it would make that job the slowest.
- **No job of `workflows/build.yml` `needs` another but `coverage`**, which needs the `test` and `test-database` matrices for their `cobertura-*` artifacts.  So the `packages` artifact can exist in a run whose lint or tests failed: anything that consumes it must `needs` the whole `build.yml` call, as `publish.yml` does, never a single job inside it.
- **Every test project of `SqlSource.slnx` is named by a leg of the `test` or `test-database` matrix of `workflows/build.yml`, or listed in `NightlyOnly` of `tests/SqlSource.Repository.Tests/CiTestProjectsTests.cs`**, which fails otherwise: CI runs no `dotnet test --solution`.
- **Every `--report-github` comes with `--report-github-summary-include-passed false`.**  A step's summary holds 1 MiB, the reporter cuts its output there, and GitHub then shows little or none of it; the passed tests of the solution alone are past the limit.
- **Only the steps `Allocation tests` and `Sync and async methods` of the jobs `test-postgres` and `test-sqlserver` of `workflows/nightly.yml` run `tests/DatabaseTests/QueryMethodAllocation` and the two `SyncAsync` projects, without coverage and on the default images alone**, since the collector allocates in the process the allocation tests measure.
- **`workflows/build.yml` and `workflows/nightly.yml` together test every supported major of each engine, each once.**  `build.yml` tests the floor and the default; the jobs `test-postgres`, `test-sqlserver` and `test-mariadb` of `nightly.yml` test every supported line between them, each named once in the job's `env`, each image pinned as rule 5 of the root `AGENTS.md` says.
  - An engine has a nightly job only once it has an image between its floor and its default, or a project only the nightly runs: MySQL has neither, so it has none.
  - A pull request that moves a floor or a default, or adds or drops a supported major, changes the other workflow in the same pull request: when the default moves to PostgreSQL 19, PostgreSQL 18 joins `test-postgres` of the nightly.
- **`workflows/coverage-comment.yml` holds a write token and handles data a fork controls.**  It is triggered by `workflow_run`, so it runs as it is on `main`, for every pull request, forks included.
  - Never add a checkout of the pull request's head to it, and never build, restore or run anything the pull request supplies.
  - It reads one file of the `coverage` artifact as text.  Keep it that way: do not extract the archive to disk, and do not drop the size and heading checks.
  - Pass every value from the event to the script through `env:`.  The head branch name is chosen by the fork; an expression inside `run:` would execute it.
  - Find the pull request from the event, never from the artifact.
  - It is bound to three names: `name: CI` in `workflows/ci.yml`, the `coverage` artifact that `workflows/build.yml` uploads, and `SummaryGithub.md` inside it.  Change one and change the workflow in the same commit.
- **Each step that starts SQL Server containers sets `SQLSOURCE_TESTS_SQLSERVER_CRASHES` to `${{ github.workspace }}/artifacts/sqlserver-crashes/<key>`, and a step `Upload SQL Server crashes...` after it uploads that folder as `sqlserver-crash-<key>`**, a key no other step of the run uses, so that a crash at a container's start keeps its dump (TD-0072).
- **An expression cannot yield an empty string from the middle of `&&`/`||`.**  `cond && '' || x` always yields `x`.  Put the empty string last, as `publish.yml` does.
- **Local actions live in `.github/actions/<name>/action.yml`**, and a job checks out the repository before it uses one.  `postgis-image` is the one way a job gets the PostGIS image, and gives its ID as the output `image-id`, which each check step reads from its own build step; it never builds after a load from the cache, since BuildKit's cache does not hold a loaded image, so the jobs of `workflows/nightly.yml` pass `use-cache: false` to build it every night.
- Fold workflow lines over the 120-character `.editorconfig` limit with `>-` or `\`.
- Run `tools/actionlint.sh` after any change.  A change to `publish.yml` or `coverage-comment.yml` is never exercised before merge: a manual run of `publish.yml` on a branch skips every job, and a pull request runs the `coverage-comment.yml` on `main`, so actionlint and a careful read are the only checks; say in the pull request that the change is untried.

> Maintenance: this file names specific files and folders.  If you rename, move, or remove them, update this file in the same commit.
