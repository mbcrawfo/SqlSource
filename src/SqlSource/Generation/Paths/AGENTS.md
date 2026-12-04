# AGENTS.md - src/SqlSource/Generation/Paths

How the path rules work: [paths](../../../../docs/architecture/generator.md#paths).

- **The lists of paths and of parsed files stay distinct ignoring case.**  A later file whose path differs only by case is left out, and `PathCollision.cs`, which alone compares normalised paths ordinally, reports it as `SQLSRC013` when a type claims it.

> Maintenance: this file names specific files, folders, types and members.  If you rename, move, or remove them, update this file in the same commit.
