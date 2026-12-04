# AGENTS.md - src/SqlSource/Generation

## Generated code

- **The attribute file and the exceptions' file compile as C# 7.3; a type's file may use C# 12, and no generated code uses anything newer.**  `AttributeSource.Text` and `Generation/Exceptions/ExceptionSource.cs` have no `#nullable` directive and no nullable annotation.  Raising the floor in `Generation/Emitting/LanguageSupport.cs` drops consumers and changes each statement of the C# floor, `git grep -n 'C# 12' -- README.md site` and the fix of `SQLSRC012` in `site/diagnostics.md`, as raising the Roslyn pin does.  See [floors](../../../docs/architecture/generator.md#language-and-framework-floors).
- **A compiler warning inside generated code is a bug.**  The driver tests collect them as `GeneratorRun.GeneratedCodeWarnings` and assert that there are none; a new kind of generated code gets a test that does the same.
- **A `methods` or `repository` query's only member is its method.**  `TypeEmitter` writes no constant or token method for it, and `Generation/Methods/MethodPlanner.cs` gives no method to one that fails a check, or to a `repository` query without a connection, so such a query gets neither; its models are unaffected.  See [query methods](../../../docs/architecture/generator.md#query-methods).
- **The names a query's methods can have come only from `Methods/MethodNames.cs`**, by its output and `method-type`, which `Methods/MethodPlanner.cs` names its methods with and `Placement/TypePlacement.cs` checks against a nested class's name (`SQLSRC009`), so the two never disagree.
- **The name of a type's, its methods' or a model's file comes from `Generation/Emitting/HintName.cs`**, built from identifier values, never the text as written.  See [hint names](../../../docs/architecture/generator.md#hint-names).

## Strategies

- **A strategy object, as `Emitting/ParameterBinder.cs` is, is chosen in the output step by one exhaustive switch and never enters the pipeline**, whose records `Methods/` plans with value equality.  See [adding a kind of method](../../../docs/architecture/generator.md#adding-a-kind-of-method).
- **A new kind of method follows [adding a kind of method](../../../docs/architecture/generator.md#adding-a-kind-of-method).**
- **A new axis is a value on the plan, `QueryMethod` or `TypeMethods`, that a phase reads from `QueryMethodContext`, never a `bool` threaded through helpers.**
- **`TypeEmitter` and `MethodPlanner` read where a member goes only from `TypePlacement`, through `UsableQueries.Of`**, never from a query's settings, so that the type's file and its methods' file agree on the files used and on each nested class's accessibility.
- **Only `TypeEmitter` passes `TypePlacement.Of` a builder for its diagnostics**; every other caller passes null, so each problem is reported once.

> Maintenance: this file names specific files, folders, types and members.  If you rename, move, or remove them, update this file in the same commit.
