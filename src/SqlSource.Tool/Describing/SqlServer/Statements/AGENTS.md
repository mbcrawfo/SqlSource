# AGENTS.md - src/SqlSource.Tool/Describing/SqlServer/Statements

- **`ParameterCopies.Rename` renames the copies of a reused parameter only through the lexer's `Parameter` lexemes**, so a string, a comment and a quoted name are left as written ([the copies and the probe](../../../../../docs/architecture/sqlserver-describer.md#the-copies-and-the-probe)).

> Maintenance: this file names specific files, folders, types and members.  If you rename, move, or remove them, update this file in the same commit.
