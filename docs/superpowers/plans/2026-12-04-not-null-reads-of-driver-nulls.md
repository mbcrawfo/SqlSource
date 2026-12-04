# Not-null reads of a driver's own null throw Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A not-null column read as a type for which the driver returns a null of its own, `DBNull.Value` or an `INullable` whose `IsNull` is true, throws `InvalidCastException("Column '<name>' is null.")`, as the vector's check does today.

**Architecture:** The type says what null it can hold, the engine says which of those its driver returns.  A `[Flags] enum NullValues { None, DbNull, SqlNull }` is computed for each column's read type: by the compilation for a type an override, a column type or a marker chose (`MappedTypeResolver`), and by text for the base map's two (`object`, `SqlVector<float>`).  `RowReaderWriter.NullValuesOf(DatabaseEngine)` gives what each driver returns; a not-null column whose kind the engine's driver returns is read into a local and checked, generalizing today's vector check.

**Tech Stack:** C# source generator (netstandard2.0, Roslyn), xUnit v3 + Shouldly, Testcontainers database tests.

**Spec:** `/Users/michael/.claude/plugins/data/implementation-manager-mbcrawfo-skills/mbcrawfo-SqlSource/mysql-mariadb-phase-0-1/card-null-reads-spec.md` (card `null-reads`, outside the MySQL/MariaDB epic).

## Global Constraints

- Same exception and message as the existing check: `throw new global::System.InvalidCastException("Column '<name>' is null.")`, the message written by `SymbolDisplay.FormatLiteral`.
- Nullable columns are unchanged.
- A column read by element, and the spatial read path (`ConversionKind.Spatial`, read through `GetStream`), get no check.
- Recorded files (sidecars, golden files) are written by the scripts and test switches, never by hand: sidecars by `tools/describe-end-to-end.sh`, golden files by `SQLSOURCE_UPDATE_GOLDEN=1`.
- `.sql` files are formatted (`./format.sh`) before they are described.
- Not an epic unit: no `unreleased-engines` label, no edit to the epic outline.
- Until 0-3 (`claude/epic-0-3-engine-keyed-rules-003c9f`) merges, touch none of: the `NullValueTypeOf` comment, `docs/architecture/generator.md` "Reading a row", TD-0139, the site limit 0-3 adds.  Task 4 waits for that merge.

## Where merged code differs from the card's assumptions

- `SqlVector<float>` is already checked on `main` (`RowReaderWriter.AppendVectorChecks`, keyed on `VectorType`).  This plan generalizes that check rather than adding a second one.
- 0-3's design keys the check on one read type per engine (`NullValueTypeOf(engine) => VectorType | null`).  That cannot name `object`, every SqlTypes type, a UDT such as `SqlHierarchyId`, or `IConvertible`, so this plan keeps 0-3's engine switch but makes it return `NullValues`, and moves "which type" to the type.  When syncing after 0-3 merges, its `NullValueTypeOf` and the `string? nullValueType` parameter of `QueryMethodLocals` are replaced by this plan's members.

## Review Focus

1. A not-null `sql_variant` column with a converter (database side `object`): the check runs before the converter sees `DBNull`.  Test in Task 2.
2. A type override to a SqlTypes struct (`System.Data.SqlTypes.SqlInt32`) on a not-null column: `.IsNull` on a struct local compiles and needs no box.  Test in Task 2 (compile test).
3. An override to `System.IConvertible` or `System.Runtime.Serialization.ISerializable`, which `DBNull` implements: checked as `DbNull`.  Test in Task 1.
4. A not-null `object` column on PostgreSQL (column-type or marker choice): checked.  Tests in Tasks 2 and 3.
5. A type that implements `INullable` *and* is the spatial read path's database side (`SqlBytes`): no check, since it is read through `GetStream`.  Test in Task 2.

---

### Task 1: Each column knows the null its read type can hold

**Files:**
- Create: `src/SqlSource/Generation/Types/NullValues.cs`
- Modify: `src/SqlSource/Generation/Types/MappedTypes/MappedType.cs`, `MappedTypeResolver.cs`, `src/SqlSource/Generation/Types/Maps/TypeMapping.cs`, `src/SqlSource/Generation/Types/PropertyType.cs`, `src/SqlSource/Generation/Types/QueryTyper.cs` (`MappingOf`, `Chosen`), `src/SqlSource/Generation/Methods/QueryMethod.cs` (`MethodColumn`), `src/SqlSource/Generation/Methods/MethodPlanner.cs` (`TryReadOutput`)
- Test: `tests/SqlSource.Tests/Generation/Types/MappedTypes/MappedTypeResolverTests.cs`, `tests/SqlSource.Tests/Generation/Types/NullValuesTests.cs` (new)

**Interfaces:**
- Produces:
  - `[Flags] internal enum NullValues { None = 0, DbNull = 1, SqlNull = 2 }` in namespace `SqlSource.Generation.Types`.  `DbNull`: `DBNull.Value` converts to the type by reference (`object`, `IConvertible`, `ISerializable`).  `SqlNull`: the type is or implements `System.Data.SqlTypes.INullable`.
  - `internal static NullValues NullValuesOfText(string readText)` on a static class `KnownNullValues` in the same file: `"object"` → `DbNull`, `RowReaderWriter.VectorType` → `SqlNull`, else `None`.  It covers the base map's texts and a converter's database side, which is always a base map's text.
  - `MappedType.NullValue` and `TypeMapping.NullValue` (`NullValues`, default `None`), `PropertyType.NullValue` (default `None`, documented as changing no model's C#, so `ModelCollector.FindDifference` does not compare it).
  - `MethodColumn.NullValue` (`NullValues`, last positional parameter, default `None`): for `Read is null`, `PropertyType.NullValue | KnownNullValues.NullValuesOfText(TypeText)`; for a whole-value converter or serializer, `NullValuesOfText(read.DatabaseText)`; `None` for `IsByElement` and `ConversionKind.Spatial`.

- [ ] **Step 1: Write the failing tests**
  - `MappedTypeResolverTests`: `Resolve_SqlTypesStruct_IsSqlNull` (`System.Data.SqlTypes.SqlInt32` → `NullValue.ShouldBe(NullValues.SqlNull)`), `Resolve_INullableItself_IsSqlNull` (`System.Data.SqlTypes.INullable`), `Resolve_InterfaceThatDbNullImplements_IsDbNull` (theory: `System.IConvertible`, `System.Runtime.Serialization.ISerializable`), `Resolve_OrdinaryType_IsNone` (theory: `System.Guid`, `string`, `object`, `int[]`), `Resolve_TypeNotFound_IsNone`.  `object` is `None` here: the keyword is the base map's text, which `KnownNullValues` covers.
  - `NullValuesTests`: `NullValuesOfText_Object_IsDbNull`, `NullValuesOfText_Vector_IsSqlNull`, `NullValuesOfText_OtherText_IsNone` (`"string"`, `"global::System.Data.SqlTypes.SqlBytes"`).
- [ ] **Step 2: Run them and see them fail** — `zsh -lc 'dotnet test tests/SqlSource.Tests --filter "FullyQualifiedName~MappedTypeResolverTests|FullyQualifiedName~NullValuesTests"'`; expected: compile errors for `NullValue` / `NullValues`.
- [ ] **Step 3: Implement.**  In `ResolveType`'s named-type path, compute the kind from the found `INamedTypeSymbol` only for `Use.Whole`: `SqlNull` when it is, or its `AllInterfaces` holds, the type `compilation.GetTypeByMetadataName("System.Data.SqlTypes.INullable")`; else `DbNull` when `compilation.ClassifyConversion(System.DBNull, type)` is an implicit reference conversion; else `None`.  Carry it through `Resolution`, `MappedType`, `MappingOf`'s `TypeMapping`, and `Chosen`'s `PropertyType`, then `MethodPlanner.TryReadOutput` sets `MethodColumn.NullValue` as the Interfaces block says.
- [ ] **Step 4: Run the tests** — same command; expected: pass.  Also `CachingMappedTypeTests` and `CachingTypeTests` pass unchanged.
- [ ] **Step 5: Commit** — `feat: a column knows the null its driver may give for its read type`.

### Task 2: The method checks a not-null column for the driver's null

**Files:**
- Modify: `src/SqlSource/Generation/Emitting/QueryMethods/RowReaderWriter.cs` (rename `AppendVectorChecks` → `AppendNullValueChecks`; add `NullValuesOf`), `QueryMethodLocals.cs`, `QueryMethodWriter.cs` (`ContextOf`), `RowsWriter.cs` (four call sites), `src/SqlSource/Generation/Emitting/QueryMethods/AGENTS.md` if it names `AppendVectorChecks`, `src/SqlSource/Generation/Methods/QueryMethod.cs` (`ReadText`'s comment)
- Test: `tests/SqlSource.Tests/Generation/Emitting/QueryMethods/QueryMethodLocalsTests.cs`, `RowReaderWriterTests.cs` (new, beside it), `tests/SqlSource.Tests/Generator/MethodCompileTests.cs`, `tests/SqlSource.Tests/Generator/ConverterMethodTests.cs`, `tests/SqlSource.Tests/Generator/MethodTests.cs` (or wherever a PostgreSQL column-type run lives), golden files

**Interfaces:**
- Consumes: `NullValues`, `MethodColumn.NullValue` (Task 1).
- Produces:
  - `internal static NullValues NullValuesOf(DatabaseEngine engine)` on `RowReaderWriter`: a switch expression, `SqlServer => DbNull | SqlNull` (SqlClient gives `DBNull.Value` for `object` and the type's `Null` for an `INullable`), `PostgreSql => DbNull` (Npgsql throws on a `NULL` for every type but `object`), `_ => throw UnexpectedEnumValueException.Of(engine)`, with the IDE0072 comment the repo uses.
  - `QueryMethodLocals`'s constructor takes `NullValues givenNulls` before `takesItems`; a value local for a column when `!column.IsNullable && (column.NullValue & givenNulls) != 0`.  `QueryMethodWriter.ContextOf` passes `RowReaderWriter.NullValuesOf(method.Engine)`.
  - `AppendNullValueChecks`: the local's read as today, then `if (valueN is global::System.DBNull)` for `DbNull`, `if (valueN.IsNull)` for `SqlNull`, the same throw.

- [ ] **Step 1: Write the failing tests**
  - `RowReaderWriterTests.NullValuesOf_EachEngine` (theory over `DatabaseEngines.All` or each member: SQL Server `DbNull | SqlNull`, PostgreSQL `DbNull`).
  - `QueryMethodLocalsTests`: `Values_NotNullColumnOfAGivenNull_TakesALocal`, `Values_NotNullColumnOfANullNotGiven_TakesNone` (`SqlNull` column with `givenNulls: DbNull`), `Values_NullableColumn_TakesNone`.
  - `MethodCompileTests.Run_QueriesOfEveryShapeOnSqlClient_Compile`: add a not-null `sql_variant` column (`value6`), a nullable one, and a not-null `nvarchar` column with a column marker or type override to `System.Data.SqlTypes.SqlString`; assert `var value6 = reader.GetFieldValue<object>(6);`, `if (value6 is global::System.DBNull)\n`, the SqlString local with `.IsNull`, and no local for the nullable one.  The run compiles.
  - `ConverterMethodTests.RunSqlServer_NotNullSqlVariantColumnWithAConverter_ChecksDbNullBeforeConverting`, modelled on `RunSqlServer_NotNullVectorColumnWithAConverter_ChecksIsNullBeforeConverting`.
  - A PostgreSQL run: `RunPostgres_NotNullColumnReadAsObject_ChecksDbNull` (a `text` column with `-> object` from the column types or a marker) and `RunPostgres_NotNullColumnReadAsSqlString_HasNoCheck` (`SqlNull` not given by Npgsql).
  - SQL Server spatial: an existing spatial test asserts no `value` local for a not-null geometry column; add the assertion if none does.
- [ ] **Step 2: Run them and see them fail** — `zsh -lc 'dotnet test tests/SqlSource.Tests --filter "FullyQualifiedName~QueryMethodLocalsTests|FullyQualifiedName~RowReaderWriterTests|FullyQualifiedName~MethodCompileTests|FullyQualifiedName~ConverterMethodTests"'`.
- [ ] **Step 3: Implement** as the Interfaces block says.  Remove the `VectorType` comparison from `QueryMethodLocals`; keep `VectorType` (the binder and the type map use it).
- [ ] **Step 4: Run the tests**, then the whole `tests/SqlSource.Tests` project.  If golden files change, run `GoldenFilesTests` with `SQLSOURCE_UPDATE_GOLDEN=1`, read the diff (only check lines may change), and run again without it.  If no golden case reads a not-null `sql_variant` column, add one to the SQL Server corpus case that already reads every type, or say why none fits.
- [ ] **Step 5: Commit** — `fix: a not-null column of object or an INullable type throws on NULL`.

### Task 3: Database tests on both engines

**Files:**
- Modify: `tests/DatabaseTests/SqlServer/EndToEnd/Queries/<the all-types query file>.sql` (a query reading `sql_variant_value` as not null, and an `nvarchar` column as not null `-> System.Data.SqlTypes.SqlString`), its `.sql.json`; `tests/DatabaseTests/SqlServer/EndToEnd/MethodAllTypesTests.cs`
- Modify: `tests/DatabaseTests/Postgres/EndToEnd/Queries/AllTypes.sql` (a query reading a nullable column as not null `-> object`), its `.sql.json`; `tests/DatabaseTests/Postgres/EndToEnd/MethodAllTypesTests.cs` (or the file that tests `AllTypes.sql`)
- Possibly: `ModelShapeTests` of either project if it lists every model.

**Interfaces:**
- Consumes: the generated check (Task 2).

- [ ] **Step 1: Write the queries** with `-- column:` markers (`-- column: sql_variant_value not null`, `-- column: nvarchar_value not null -> System.Data.SqlTypes.SqlString`; PostgreSQL `-- column: <col> not null -> object`), each over the seed's row that holds `NULL` in every column (SQL Server's row 2, `SqlServerAllTypesRows.NullRowId`; PostgreSQL's equivalent).  Run `./format.sh`, then `tools/describe-end-to-end.sh` for the engines touched.
- [ ] **Step 2: Write the tests**: `GetVariant_NullInANotNullObject_ThrowsInvalidCastException`, `GetSqlString_NullInANotNullSqlString_ThrowsInvalidCastException` (SQL Server), `GetAsObject_NullInANotNullObject_ThrowsInvalidCastException` (PostgreSQL), each asserting `thrown.Message.ShouldBe("Column '<name>' is null.")`, plus one read of the full row each, which reads the value.  Each test gets a comment naming the driver's behaviour, as the vector test has.
- [ ] **Step 3: Run them** — the database test commands of `tests/DatabaseTests/README.md` for the two projects, filtered to the new tests; expected: pass.  Then without the fix (stash nothing: reason from Task 2's tests) — not required.
- [ ] **Step 4: Commit** — `test: a NULL in a not-null object or SqlTypes column throws on both engines`.

### Task 4: Documents (after 0-3 merges)

**Files:**
- Delete: `docs/tech-debt/TD-0139-*.md`
- Modify: `docs/architecture/generator.md` "Reading a row" paragraph only; the comment 0-3 corrected on its `NullValueTypeOf` (now `NullValuesOf`); `site/reference/query-methods.md` "How a row is read" (the bullet that says the method checks a null `vector` itself becomes the list of what it checks: `sql_variant`, `vector`, a SqlTypes type and any `object` column on Microsoft.Data.SqlClient, an `object` column on Npgsql) and the site limit and troubleshooting row 0-3 adds; any `site/` page that still says otherwise.
- Check: `examples/` for a not-null `object`/`sql_variant` column (update its sidecar with `tools/describe-end-to-end.sh` if its generated code changed); `docs/architecture/generator.md`'s table row "Reading a row, by engine" (outside the paragraph: if it is now wrong, raise it with the manager rather than editing it).

- [ ] **Step 1:** sync with `main` after 0-3 merges; resolve 0-3's `NullValueTypeOf` and `nullValueType` against Tasks 1-2's members.
- [ ] **Step 2:** make the edits above; run `./format.sh` and `./pre-commit-validation.sh`.
- [ ] **Step 3: Commit** — `docs: not-null reads of a driver's own null throw`.
