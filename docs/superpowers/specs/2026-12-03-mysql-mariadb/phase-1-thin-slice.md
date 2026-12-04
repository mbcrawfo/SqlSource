# Phase 1 - the engines exist, dark, and one query goes all the way

Part of the [MySQL and MariaDB epic](../2026-12-03-mysql-mariadb-epic-design.md).  Read the outline first.  Ids such as G11 are rows of the [audit](audit.md); "the findings" is `verified-findings.md`, written by 0-1a, 0-1b and 0-1c.

At the end of this phase one plain `SELECT` of base columns is described on MySQL and on MariaDB, its sidecar is written, the generator emits a method for it, and an end-to-end test runs that method against each server, on the default and the floor image, in CI.  Nothing else works yet.  The point is to prove the risky parts early: the dark switch, the reflection into `MySqlConnector`, the harness, the CI legs and the scripts.

**Each sub-phase has a spec of its own**, written from the code on 2026-12-03 and checked against its neighbours.  Each describes the code as it was that day and, where it builds on an earlier unit, as that unit's spec leaves it; a session reads what the earlier units merged before it plans.

| Unit | What is true when it is done | Needs | Merges after |
|----|----|----|----|
| [1-1a](../2026-12-03-mysql-mariadb-1-1a-dark-switch-design.md) | One switch, off by default, is read at the generator's parse and the tool's plan, and `SqlDescribableDialects` answers through it; no engine exists yet, so nothing can differ, and two golden cases hold what a `mysql` and a `mariadb` file get with it off.  `DarkEngines` exists for the documentation tests | 0-2, 0-4a | |
| [1-1b](../2026-12-03-mysql-mariadb-1-1b-engine-members-design.md) | `DatabaseEngine.MySql` and `MariaDb` exist with an arm in every switch: data where the answer is known, inert where the switch runs for every engine, a throw naming its unit elsewhere.  The outline's "Stubbed arms" table is written | 1-1a, 0-3, 0-4b | |
| [1-1c](../2026-12-03-mysql-mariadb-1-1c-dark-guards-design.md) | A bundle of a dark engine replays only when asked; the documentation tests pass over a dark engine's diagnostics; the describer-revision guard holds a dark engine's fingerprints without asking for a raised revision | 1-1b | |
| [1-2](../2026-12-03-mysql-mariadb-1-2-generator-slice-design.md) | With the switch on, the generator reads a `mysql` or `mariadb` sidecar entry (`MySqlType`) and emits a query method for a `SELECT` of integer and string columns | 1-1b, 0-1b | |
| [1-3a](../2026-12-03-mysql-mariadb-1-3a-harness-design.md) | The harness starts MySQL and MariaDB from pinned images in the registry and checks each image's version | 0-1a, 0-7a | |
| [1-3b](../2026-12-03-mysql-mariadb-1-3b-projects-and-ci-design.md) | `tests/DatabaseTests/MySql` and `MariaDb` exist with a smoke test, shared sources linked from `MySqlFamily/`, their scopes, and a CI job each on default and floor: nine jobs start together | 1-3a, 1-1a, 0-5, 0-6 | |
| [1-4](../2026-12-03-mysql-mariadb-1-4-describer-connection-and-open-design.md) | `MySqlFamilyDescriber` opens a session on either engine, refuses the wrong server and one below the floor, and shows no secret; `MySqlFlavour` exists | 1-1b, 1-1c, 1-3b, 0-4b, 0-1a | |
| [1-5a](../2026-12-03-mysql-mariadb-1-5a-prepare-and-its-metadata-design.md) | The session prepares a statement without running it and reads the prepare's column and parameter definitions by reflection, pinned to the driver's version | 1-4 | |
| [1-5b](../2026-12-03-mysql-mariadb-1-5b-describe-a-plain-select-design.md) | The session describes a `SELECT` of base columns with parameters, and the first fixtures are recorded on each engine | 1-5a, 1-2, 0-1c | |
| [1-6](../2026-12-03-mysql-mariadb-1-6-end-to-end-slice-design.md) | In each database project a `.sql` file is described by the tool, built by the generator and run against the container; `docs/architecture/mysql-describer.md` exists | 1-5b | |

## What the specs changed from the first briefs

- **Some arms cannot throw (1-1b).**  A few switches run for every engine in every build, so a throwing arm there would drop all output with the switch off.  Those arms are inert: they answer "this engine has none" until their unit.
- **Off holds for a hand-written sidecar (1-1a, 1-1b, 1-2).**  A sidecar is read whatever its file's dialect, so the describer revision and the sidecar reader take the switch, and the `unreleased-off` cases hold a hand-written `mysql` sidecar.
- **The switch is read at gates, not in arms (1-1a).**  `ParsedSqlFile` gains the file's describing engine, null when the dialect is not describable, and everything after the parse reads that.  The tool's manifest gains a line only when the property is `true`, so a manifest of today is unchanged.
- **The describers are registered always (1-4).**  The tool's host is made before any project is read, so the switch cannot gate registration; `SqlDescribableDialects` gates whether a file reaches a describer.
- **A statement cannot be closed alone (1-5a).**  `MySqlConnector` has no public close for one prepared statement; the session resets the connection after each prepare.  0-1a measured that a reset closes every statement on the server and leaves the driver's own cache, so a repeated text is answered from it; 1-5a's spec says what its plan chooses.
- **Scope lines are added by the unit that creates the files (1-3b, 1-4, 1-5b).**  A test fails a scope pattern that matches no file.
- **Nightly starts eight jobs, not nine, until 5-10a (1-3b).**  MySQL has no in-between image, so its nightly job has nothing to run before then.
- **The slice's parameters (1-5b).**  A `-- param:` declaration types a parameter on both engines; without one, MySQL's server types it and MariaDB's describe fails, so the slice's MariaDB queries declare theirs.
- **The describer's page starts earlier (1-4, 1-5a).**  Each writes its part of `docs/architecture/tool.md`; 1-6 creates `mysql-describer.md`.

## What the review of 2026-12-04 changed

- **The describer's own SQL (1-4, 1-5a).**  A name the describer looks up can come from the user's SQL.  Every command of its own that carries a value is prepared, and none builds SQL from a name.
- **One connection-string setting is refused at open (1-4), after the second review.**  A value can end its string only when `NoBackslashEscapes=true` is set and the session lacks that mode, at connect or after a reset to the global mode; the option with a session or a global mode that lacks it is refused, and the help says to remove the option.  Without the option a value cannot end its string, but on a session with the mode its backslashes are doubled (0-1a).  The first fix refused any difference and advised setting the option, which would have steered users into the unsafe pairing.
- **A column computed from a parameter is refused (1-5b)**, until 2-5 settles how to describe it: the prepare's type and the run's differ.
- **No switch parameter has a default (1-1a, 1-1b, 1-2).**  With one, test support would read the family's entries by name alone and nothing would fail.
- **The optional filter (1-5b).**  A use of a parameter that gives the server no context does not vote on its type.
- **Privilege errors at prepare get a fixed text (1-5a)**, since their messages name the account and the client's host.
- **Release notes (1-1a).**  The epic's pull requests carry a label that `.github/release.yml` leaves out of generated notes.
- **1-3b no longer waits for 1-2**; 1-5b adds the scope lines for the generator's family files.
- **A projection of each family job's time at parity** is part of 1-3b's and 1-6's "done when", for the owner to rule on the CI ceiling before phase 2.

## Units that were split

1-1, 1-3 and 1-5 of the first plan were each more than one agent session, and are 1-1a, 1-1b and 1-1c, 1-3a and 1-3b, 1-5a and 1-5b.
