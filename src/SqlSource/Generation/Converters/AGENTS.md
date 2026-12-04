# AGENTS.md - src/SqlSource/Generation/Converters

- **A library's class of conversions is written through `Generation/Converters/ConversionClass.cs` from the one table that gives its edges**, as `Generation/Converters/NodaTimeConversions.cs` does, so an edge never names a method the class lacks; it names the library's types as text alone, `global::`-qualified.  A new library adds its edges to `Of` and its text to `SourceOf` in `Generation/Converters/LibraryConverters.cs`, and declares its class with `ClassDeclaration` there, which marks it embedded.  `Generation/Converters/NetTopologySuiteConversions.cs` has no edges, only the instances of the spatial read path.  See [converters](../../../../docs/architecture/generator.md#converters).

> Maintenance: this file names specific files, folders, types and members.  If you rename, move, or remove them, update this file in the same commit.
