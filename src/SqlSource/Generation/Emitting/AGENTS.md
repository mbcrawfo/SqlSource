# AGENTS.md - src/SqlSource/Generation/Emitting

See [emitting](../../../../docs/architecture/generator.md#emitting).

## The start of a file

- **A type's file starts with `TypeEmitter.HeaderLines`, then `TypeEmitter.ProtectedPragma` (CS0628) when it writes a protected member or nested class of a sealed type**, writes strings with `SymbolDisplay.FormatLiteral`, never as raw string literals, and uses `\n` line endings.
- **The one pragma inside a method is the `#pragma warning disable CA2100` and its `restore`** around the `CommandText` of a query whose tokens or lists build its SQL at run time, which the analyzer reports even in generated code; keep it ([why](../../../../docs/architecture/generator.md#query-methods)).

## Nested classes

- **A nested class is opened only by `TypeEmitter.OpenNestedClass`**, as `static partial` with one accessibility, so the two files' parts of it merge.

> Maintenance: this file names specific files, folders, types and members.  If you rename, move, or remove them, update this file in the same commit.
