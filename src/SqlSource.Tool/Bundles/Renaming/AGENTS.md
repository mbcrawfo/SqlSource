# AGENTS.md - src/SqlSource.Tool/Bundles/Renaming

- **`IEngineRenaming.cs`'s shape is fixed by its contract in [`bundles.md`](../../../../docs/architecture/bundles.md#the-engines-contract)**, which PostgreSQL's part and SQL Server's are built against.  It changes only by the agreement of both engines' parts, and its contract changes with it.
- **Everything an engine decides is behind the switch of `EngineRenamings.cs`.**  The neutral part asks the engine's part and never names an engine.
- **A renaming refuses what it cannot rename safely, and never guesses or blanks a value**: it returns a `RenamingRefusal` at the place, with the token found.
- **A member with no `FieldRule` is a refusal**, at its place.  A member the pipeline reads gets a rule, and any other `FieldRule.Drop`.
- **Every replacement comes from the run's `NameMapping`**, through `IRenamingScope`; an engine's part writes no name of its own making.
- **The token check trusts nothing the renaming kept** but the mapping's replacements, the spellings it kept from an engine's row and the engine's words, so a fix that makes it pass by trusting the renamer, or a spelling kept through `IRenamingScope.Keep`, defeats it.

> Maintenance: this file names specific files, folders, types and members.  If you rename, move, or remove them, update this file in the same commit.
