# 0-2 - Sidecar types and typing fail the build for a new engine: implementation plan

**Spec:** [`2026-12-03-mysql-mariadb-0-2-sidecar-types-and-typing-design.md`](../specs/2026-12-03-mysql-mariadb-0-2-sidecar-types-and-typing-design.md).  **Epic:** [outline](../specs/2026-12-03-mysql-mariadb-epic-design.md).

**Goal:** a new member of `DatabaseEngine`, or a new record under `SidecarType`, fails the build (IDE0072, IDE0010) or a test that reads the enum at every place of the sidecar's reader, writer and comparer, the typer, the describer revision and the type-map check, until it is named there.  No behaviour changes: no golden file, fixture, sidecar or diagnostic differs.

**Code against the spec.**  Read at `9ba738ef` (`main`, 2026-12-04).  Every place the spec names is as it says.  The search for other branches on the records finds only the places the spec lists and the four files of one engine's own code it puts out of scope.  No sibling unit has merged.

**Execution.**  The tasks are small and touch the same few files in sequence, so they are built inline in this session, test-first, rather than by subagents.

## Choices the spec leaves to the plan

- **Files.**  `Snapshot/SidecarEngine.cs` (the enum), `Snapshot/SidecarEngines.cs` (`Of`), `Snapshot/SidecarTypeShape.cs`.  Members after the first: `Postgres`, `SqlServer`, in the order of `SidecarValues.Engine`.
- **The comment at each switch** is one line: `// IDE0072 fails the build here for a member of SidecarEngine this switch does not name.` (or IDE0010, `SidecarTypeShape`, as the place is).
- **`TypeOf`'s `SQLSRC246`** is one private method, `NoCSharpType(owner, name, typeName, typing)`, that adds the diagnostic and returns null; the null test before the switch and the `OtherEngine` arm both return it.
- **`SidecarEngines`' tests** are a class of their own, `Snapshot/SidecarEnginesTests`, which takes over `SidecarModelTests.Engine_Names_AreTheCanonicalNamesOfTheDialects`.
- **`KeyOf` and `DatabaseTypeOf`** become switch expressions over `type.Shape` whose `Postgres` and `SqlServer` arms call a private method holding today's statements for that record (`PostgresKeyOf`, `PostgresDatabaseTypeOf`, `SqlServerDatabaseTypeOf`).

## Task 1 - Check the analyzers first

- [ ] Add `SidecarTypeShape` and `Shape` (task 2), write `SidecarWriter.WriteType` as the `switch` statement, leave out its `OtherEngine` case, and build `src/SqlSource`: IDE0010 must be reported.  Write `SidecarTypeReader.Read` over `SidecarEngines.Of(engine)` without the `Other` arm: IDE0072 must be reported.  Put both arms back.  If IDE0010 does not report the statement, write that place as an expression.

## Task 2 - The two closed sets

- [ ] Tests first: `tests/SqlSource.Tests/Snapshot/SidecarEnginesTests.cs`.
  - Each constant of `SidecarValues.Engine`, by reflection (`GetFields(Public | Static)`, `GetRawConstantValue`), gives a member that is not `Other`, no two the same; every member but `Other` is given by one constant.
  - `"sqlite"`, `""`, `"Postgres"`, `"MSSQL"`, `"postgres "` give `Other`.
  - For each member of `DatabaseEngines.All`, `SqlDialectName.Canonical(SqlDescribableDialects.DialectOf(engine))` is a constant of `SidecarValues.Engine`, and the constants are exactly those names, each once.
  - Remove `SidecarModelTests.Engine_Names_AreTheCanonicalNamesOfTheDialects`.
- [ ] Tests first: `tests/SqlSource.Tests/Snapshot/SidecarTypeShapeTests.cs`.  One instance of each record (`TestSidecars.Postgres()`, `TestSidecars.SqlServer(...)`, `new OtherEngineType("x")`): their runtime types are exactly the non-abstract subclasses of `SidecarType` in `typeof(SidecarType).Assembly`, and their `Shape`s are exactly `Enum.GetValues<SidecarTypeShape>()`, each once.  A `PostgresType`'s `ToString()` does not contain `Shape`.
- [ ] Code: the three files; `SidecarType` gains `internal abstract SidecarTypeShape Shape { get; }`, each record `internal override ... => SidecarTypeShape.<member>;`.  Update the summary of `SidecarType`.

## Task 3 - The reader and the revision

- [ ] Test first: `DescriberRevisionsTests.Of_EachEngineOfTheFormat_IsAtLeastOne`, over the constants by reflection.
- [ ] `SidecarTypeReader.Read` switches on `SidecarEngines.Of(engine)`: `Postgres`, `SqlServer`, `Other => ReadOther`, discard throws.  `DescriberRevisions.Of` the same: the two constants, `Other => null`, discard throws.  Signatures unchanged.

## Task 4 - The writer and the comparer

- [ ] `SidecarWriter.WriteType`: null first, then `switch (type.Shape)`, `OtherEngine` writes the name as `default:` did, `default:` throws.
- [ ] `SidecarComparer.Type`: name and bind name as today, then `Facets(committed, described)`: null when the shapes differ, else a switch expression over the shape, `OtherEngine => null`, discard throws.
- [ ] The existing tests of an unknown engine hold the named arms; run `Snapshot/` tests.

## Task 5 - The typer

- [ ] Tests first, in `QueryTyperTests`: a column of `OtherEngineType("INTEGER")` in a `postgres` entry gives no query and `SQLSRC246` with `column 'c0'`, `INTEGER` and the describe help; a parameter of `OtherEngineType` whose `-- param: @p0 -> long` marker gives a C# type gives the same for `parameter 'p0'`.  Both pass today (the `default:` arms); they hold the named arms after the change.
- [ ] `Chosen` and `TypeOf` become `switch (type.Shape)` statements with the arms the spec gives; `TypeOf` tests null first.  `KeyOf` and `DatabaseTypeOf` become switch expressions.  The engine assignments stay in the arms.
- [ ] `ModelReader.IsArrayType` becomes `IsPostgresArray`; its comment and `IsPostgisAtItsLeaf`'s say that `false` for another record is the answer, not a fallback.

## Task 6 - The describable dialects and the type-map check

- [ ] Test first: `SqlDescribableDialectsTests.All_EnginesOfItsDialects_AreTheEnumInOrder`: `All.Select(EngineOf)` equals `DatabaseEngines.All`.
- [ ] `SqlDescribableDialects.All` is `ImmutableArray.CreateRange(DatabaseEngines.All, DialectOf)`.  `SidecarChecker.HasTypeMap` returns `SqlDescribableDialects.Contains(dialect)`, its comment saying that `SQLSRC243` is kept, unreachable, by the owner's decision.

## Task 7 - Documents

- [ ] `docs/architecture/generator.md`: "Snapshot" and "Reading a sidecar" (the two enums, who switches on which, `SidecarEngines.Of` the one fallback); "Sidecars" item 1 (`HasTypeMap` reads `SqlDescribableDialects`); "Types" item 3 (the typer switches on the type's shape); "Adding a database engine" steps 2 and 3, and a new step, "What no switch reaches", with each item of the spec checked against the code.  Leave the paragraphs 0-4a owns (the hash's input, how the dialect reaches the parse).
- [ ] `src/SqlSource/Snapshot/AGENTS.md`: one rule for `Shape` and `SidecarEngine`; the test that holds the names is `SidecarEnginesTests`.
- [ ] `src/SqlSource/Parsing/AGENTS.md`: the line on `SqlDescribableDialects` says `All` is one dialect for each `DatabaseEngine`.
- [ ] The outline's row of 0-2 becomes `done`.

## Task 8 - Measure, validate, review

- [ ] Time and allocation of the hot paths, before and after, from a `Stopwatch` loop over a `Release` build: `SidecarReader.Read` of a realistic sidecar, and `QueryTyper.Type` of a file's entries.  Numbers go in the PR description.  `SidecarReaderAllocationTests` keeps its budget.
- [ ] `./format.sh`, then `./pre-commit-validation.sh`.  Check that no golden file, fixture or sidecar changed (`git status`).
- [ ] `/branch-review:review --base origin/main` until clean.
