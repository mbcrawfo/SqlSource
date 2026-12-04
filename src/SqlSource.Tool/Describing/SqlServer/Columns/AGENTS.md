# AGENTS.md - src/SqlSource.Tool/Describing/SqlServer/Columns

- **A stored column, a row's hidden flag and a missing `is_nullable` are read through `SqlServerColumns.IsStored`, `SqlServerColumns.Visible` and `SqlServerColumns.NullableAsRecorded`, never by a spelling of the rule**, so that the builder, the matcher, the proofs and the widening of a CLR column cannot differ on them.

> Maintenance: this file names specific files, folders, types and members.  If you rename, move, or remove them, update this file in the same commit.
