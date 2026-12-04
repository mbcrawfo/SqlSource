# AGENTS.md - src/SqlSource.Tool/Describing/Postgres/Types

- **The facets, `length`, `precision` and `scale`, are decoded from the modifier by `TypeModifiers` and never parsed from the text.**
- **A type's `name` is the tool's own spelling (`PostgresTypeNames`), and a modifier is spelled by the server** ([type names](../../../../../docs/architecture/postgres-describer.md#type-names)).
- **`bindName` is written on a parameter's top-level type alone**: never on a column's type, on an `element`, a `base` or a `subtype`, and never with a modifier.  `PostgresBindNames` computes the candidate from the catalog rows alone, whatever the `search_path`.

> Maintenance: this file names specific files, folders, types and members.  If you rename, move, or remove them, update this file in the same commit.
