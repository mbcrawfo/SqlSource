# AGENTS.md - examples

## What an example is

1. **Small and representative.**  A few queries in each folder show the common path and a few of the settings a user reaches for.  Coverage belongs in the end-to-end projects under `tests/`, never here.
2. **No tests, and nothing runs.**  The project is a library in `SqlSource.slnx` that compiles.  Its classes call the generated code as a user's code would, so a stale sidecar or a model that changes shape breaks the build.
3. **Only what the manual recommends.**  The project file, its `sqlsource.json`, the queries and the code are what a user may copy, so code read through Dapper follows every point of [the guide](../site/guides/dapper.md#models-through-dapper) and of its section for the project's database.
4. **One folder per output**, `Sql/`, `Models/`, `Methods/` and `Repository/`, set as the project's README says.  `Models/` keeps its one class on `Source = "."` and the other folders take the `.sql` file named for each class, so both forms are shown.
5. **Anything only the repository needs is marked.**  The project file references the generator as the package adds it, with `ReferenceOutputAssembly="false"`, and imports the package's props and targets by path; its comments and the README say what a user writes instead.

## Keeping them current

1. **The sidecars are written by `tools/describe-end-to-end.sh`, never by hand.**  Run it after a change to a query or to a project's `schema.sql`, and read its diff.
2. **Format a query with `./format.sh sql` before you describe it**, since formatting changes its hash and makes the sidecar stale.  The examples meet every sqlfluff rule, since users copy them: what an example exists to show, such as `SELECT *`, keeps its form with `-- noqa: <rule>` and the reason on the line above.
3. **A project sets no `database`.**  Its queries belong to the default logical database of its dialect, `postgres` or `mssql`, so a run has one database: the README's `SQLSOURCE_CONNECTION`, the same line in `.env.example`, and the connection `postgres=` or `mssql=` in `tools/describe-end-to-end.sh` all depend on it.
4. **`schema.sql` names no owner, role or database.**  The Compose file and the script each run it in a database of their own, PostgreSQL's Compose file as its own user and the script as `postgres`, SQL Server's both as `sa` in a database `examples`, and both must give the sidecars the same answer.
5. **Each README's links to the manual are relative.**  It is not a packed readme.
6. **`tools/check-package-install.sh` copies `PostgresExamples/Models/Users.sql` and its sidecar, and changes the SQL of `GetUser`**, so moving, renaming or changing that query changes the script in the same commit, and `needs_packages` of `pre-commit-validation.sh` lists its files.

## Adding a database

A new database gets a project of its own, `examples/<Engine>Examples`, by the pattern of `PostgresExamples` and `SqlServerExamples`: its Compose file and `schema.sql`, the four folders, a README, an entry in `SqlSource.slnx` under `/examples/`, its sidecars written by the same script, and a `.sqlfluff` that sets the sqlfluff dialect of its database.

Moving or renaming an example project, or adding one, changes `POSTGRES_EXAMPLES` or `SQLSERVER_EXAMPLES` and its connection in `tools/describe-end-to-end.sh` in the same commit.

> Maintenance: this file names specific files and folders.  If you rename, move, or remove them, update this file in the same commit.
