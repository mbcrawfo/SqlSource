# AGENTS.md - src/SqlSource.Tool/Describing/Postgres/Columns

- **A column with an origin is `nullable` `false` only when the catalog says `NOT NULL`, its origin is a table that has no inheritance child, no foreign partition and no `INSTEAD` rule, and either the query is not gated or the walk proves that no outer join null-extends its relation instance** ([nullability](../../../../../docs/architecture/postgres-nullability.md#nullability)).  A column of no origin, of a view or written by an `INSERT` is `false` only by the walk's `expression` or `set-operation` answer.

> Maintenance: this file names specific files, folders, types and members.  If you rename, move, or remove them, update this file in the same commit.
