# AGENTS.md - tests/DatabaseTests/MySqlFamily

- **A file here is compiled by both `MySql` and `MariaDb`, and its namespace is `SqlSource.DatabaseTests.MySqlFamily`**: it names neither project.
- **It reaches the project's fixture and collection only through the global aliases `FamilyDatabases` and `UsesFamily`**, which each project's `FamilyAliases.cs` declares; a file that names `MySqlDatabases` does not compile in `MariaDb`.
- **What differs by engine reaches a test through a member of `FamilyDatabases`, never a branch on the engine.**
- **A test of `EndToEnd/` names a generated method or model as the project's own, through the `global using` of the project's `EndToEnd` namespace in its `FamilyAliases.cs`**, so both projects' `.sql` files name the same queries; a query of one engine alone is tested in that project.
- **A schema or seed of a project's `EndToEnd/app/` holds no `DELIMITER`**: the fixture runs it whole through the driver and `tools/describe-end-to-end.sh` pipes it into the client, and only the client reads one.
- **No `.sql` file, sidecar or settings file here**, since two projects would read it ([TD-0033](../../../docs/tech-debt/TD-0033-sql-file-that-two-projects-list-has-one-sidecar.md)); `TestLayoutTests` holds it.

> Maintenance: this file names specific files and folders.  If you rename, move, or remove them, update this file in the same commit.
