# AGENTS.md - src/SqlSource/Generation/Placement

See [placement](../../../../docs/architecture/generator.md#placement).

- **`PlacementChecks.VisibilityReason` checks a written visibility, and `MethodPlanner.ModelsNotFit` a default that `TypePlacement` sets without `PlacementChecks.DefaultVisibility`**, the repository's `public`, reporting SQLSRC123.  `DefaultVisibility` itself never gives what `VisibilityReason` or `MethodModelsReason` refuses.
- **Whether a query method can take or return its models is `MethodPlanner`'s to judge, through `PlacementChecks.MethodModelsReason`**, never a check here: only the plan sees a query's models, and a refusal leaves out the method, not its file.
- **`protected` is refused only where C# forbids it**, CS1057 and CS0666; on a sealed type it is written, and both files start with `TypeEmitter.ProtectedPragma`.

> Maintenance: this file names specific files, folders, types and members.  If you rename, move, or remove them, update this file in the same commit.
