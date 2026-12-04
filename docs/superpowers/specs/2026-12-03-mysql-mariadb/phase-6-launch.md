# Phase 6 - launch

Part of the [MySQL and MariaDB epic](../2026-12-03-mysql-mariadb-epic-design.md).  Read the outline first, then `site/AGENTS.md` and root `AGENTS.md` rule 4, which govern everything here.

Until this phase, nothing a user reads says MySQL or MariaDB is supported, and the dark switch keeps both off.  This phase writes the examples and the manual and removes the switch.

**How this phase lands.**  Its sub-phases merge into `integration/mysql-mariadb-launch`, and one final pull request brings them to `main` together, so that no commit of `main` has the engines on without their manual, or the manual without the engines.  It is a manager run of its own in integration-branch mode; the owner merges the final pull request.  **The final pull request is merged by squash.**  The repository allows merge commits, and a merge commit would make the branch's intermediate commits ancestors of `main`: commits with the manual and no engines, or the reverse.

**Rules of every sub-phase here.**

- **The order is 6-1 at any time; 6-2 and 6-3; then 6-4; then 6-5.**  The pages link each other: today's PostgreSQL pages link `diagnostics.md` thirty times, and `diagnostics.md` links database pages on 34 lines, and `UserDocsLinksTests` follows every link with no exemption.  So 6-2 and 6-3 link only anchors that exist when they merge, and 6-4, which writes the diagnostics' sections, adds the links both ways.
- **`DarkEngines` shrinks as the manual grows.**  1-1b's test fails when a diagnostic on the list has a section or a link.  6-4 removes each id from `DarkEngines.Diagnostics` in the commit that writes its section.  The engines stay on the list, and the switch stays, until 6-5.
- A database folder may exist before every tab group has its tab: `SiteStructureTests` passes over a held engine's folder there.  It does not pass over `Limits_OfEveryPage_EachHasItsEntryInTroubleshooting`, so 6-2 and 6-3 each add their pages' rows to `site/guides/troubleshooting.md` themselves.
- **The switch is still off by default in this phase.**  `UserDocsSamplesTests` parses each `sql mysql` and `sql mariadb` sample under the dialect's own gate (1-1a), so a sample's `-- type-override:` marker is read by the family's rules.  6-1 sets `SqlSourceUnreleasedEngines` in the two example projects so that they build; 6-5 removes it there with every other setting of it.
- **The nightly does not run on the integration branch**: its schedule is the default branch's and its pull-request filter names `main`.  Before the final pull request is opened, the nightly is run on the branch by hand (`gh workflow run nightly.yml --ref integration/mysql-mariadb-launch`) and must be green.
- **The run's settings.**  Units merge into the integration branch by merge commit, as the repository's pull requests do; the final pull request is squashed and the owner merges it; a whole-feature review runs before it.
- The manual states what SqlSource does, as fact, and describes effects, never internals: no describer, plan, `EXPLAIN`, prepare, sidecar field, or tech-debt id.
- A `sql` sample's info string names its dialect (`sql mysql`, `sql mariadb`); the tests parse it.
- Every limit that phases 2 and 3 decided is stated where a user will look for it.  The outline's "Limits the manual states" lists them.

## 6-1 The example projects

**Goal.**  `examples/MySqlExamples` and `examples/MariaDbExamples` show what a user writes and gets, as the other two examples do.

- Each has `Sql/`, `Models/`, `Methods/` and `Repository/` with about twelve `.sql` files, a `schema.sql`, `sqlsource.json`, `.env.example`, `.sqlfluff`, a README, and a `docker-compose.yml` on the engine's pinned default image.  The queries are the engine's idiom, not a translation of PostgreSQL's.
- Sidecars are written by `tools/describe-end-to-end.sh`; the projects build with the solution; the templater's corpus is written again.
- `examples/AGENTS.md`, `Directory.Packages.props`' comments and root `AGENTS.md` rule 5 (through 0-7a's registry) name the new compose files' image tags.

## 6-2 The manual's MySQL pages, and 6-3 its MariaDB pages

**Goal.**  `site/reference/databases/mysql/` and `site/reference/databases/mariadb/` each hold the five pages every database has: `index.md`, `nullability.md`, `types.md`, `libraries.md` and `query-methods.md`.

- `index.md`: supported versions (the floor and the newest tested), the driver and its lowest version, the connection string, what differs from the other databases.
- `nullability.md`: when a column is nullable and when not, in the user's terms: outer joins, views, `ROLLUP` on MariaDB, and how to say a column is not null when SqlSource cannot tell.
- `types.md`: every type and its C# type, the type keys, and the limits of 3-8.
- `libraries.md`: Json, NodaTime, NetTopologySuite.
- `query-methods.md`: transactions, isolation levels, collection methods and what a failed batch reports, list parameters and their limit.
- Each engine's pages are written for a reader who uses only that engine.  The two folders may share structure but not by linking one to the other for a fact.

## 6-4 The shared pages, the readmes and the diagnostics

**Goal.**  Every page that names the supported databases names four, and every diagnostic of the family has its section.

- `site/reference/databases/index.md` (the support table, which `SupportedVersionsTests` ties to the images), `other.md`, `site/guides/other-databases.md`, `site/reference/dialects.md`, `settings.md`, `parameters.md` (parameters the server cannot type, and `-- param:`), `site/guides/sqlfluff.md` (a file under `ansi-quotes` or `no-backslash-escapes` cannot be linted), `troubleshooting.md`.
- **Every tab group on the site gains a tab for each new database folder**, which `SiteStructureTests` requires.  The builder counts them first; if they pass what one session can write well, the count goes to the owner as a split.
- `site/diagnostics.md`: a section for each id in `DarkEngines`, and new wording for `SQLSRC209`, `SQLSRC121`, `SQLSRC127` and the others the audit lists as text.
- **The change a user of today sees**: a `mysql` or `mariadb` file's `-- type-override:` marker is now read by the family's key rules, so a PostgreSQL-only key in such a file becomes an error.  The page that documents the marker says so, and so does the launch note of 6-5.  The second such change: a repository of another database that holds a `MySqlConnector` connection now gets `SQLSRC033` for it (3-5); the page of that diagnostic and the launch note say so.  Any other difference that the owner accepted for the dark period (outline, "Open decisions": the settings file's keys, the list-parameter rules) is listed with them.
- `src/SqlSource.Tool/README.md` within its size cap; `CONTRIBUTING.md`; `schemas/sidecar-v1.schema.json`'s descriptions.
- **`README.md` is the owner's.**  The sub-phase brings the owner the list of what it needs, and edits only links.

## 6-5 Switch on

**Goal.**  The engines are on for everyone, and nothing of the dark period is left.

- Delete `SqlSourceUnreleasedEngines`, `SQLSOURCE_UNRELEASED_ENGINES`, every read of them, and the lines that set them in test projects, the example projects and scripts, and the `Golden/unreleased-off/` cases of 1-1a, which hold what an off switch gave and have nothing left to hold.  `SqlDescribableDialects.All` names four dialects.
- Delete `DarkEngines`; the documentation tests now hold for four engines with no exemption.
- A test fails if either name of the switch appears anywhere in the repository outside `docs/superpowers/`, whose documents are a record.
- The exemption of `DescriberRevisionGuardTests` (1-1b) ends.  Both engines launch at describer revision 1, with every fixture and sidecar recorded on the final commit.
- `docs/architecture/` no longer mentions the switch.  `docs/deferred/D-0001`, D-0002 and the tech-debt index are checked against what shipped.
- **The launch note.**  The repository has no changelog: `publish.yml` generates a release's notes from pull request titles, and 1-1a excluded the epic's pull requests from them by the label `unreleased-engines`.  **The exclusion stays until the launch release is published**: a release's notes are generated when it is cut, and without the exclusion they would list every labelled pull request since the last tag and bury the launch.  The owner removes `.github/release.yml`'s entry and the `AGENTS.md` rule about the label after that release; this unit says so in its pull request and hands the owner the text for the release: that MySQL and MariaDB are supported, with what versions and driver, and each change a user of today sees.  The final pull request's title and body carry it, since the squash makes them the commit.
- Check `VersionPrefix` against the newest tag, as root `AGENTS.md` asks, and ask the owner for the version.
- Close the outline: its head says what was delivered differently from the plan, as the earlier epics' outlines do.

**Done when.**  The final pull request's CI passes with the switch gone, the site builds with no warning, `sqlsource describe --check` passes on every example, and the owner has merged.

**Order.**  6-1 at any time; 6-2 and 6-3 side by side; 6-4 after both; 6-5 last.
