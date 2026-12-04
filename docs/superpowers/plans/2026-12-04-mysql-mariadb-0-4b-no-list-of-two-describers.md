# 0-4b - No list of two describers: implementation plan

**Spec:** [`2026-12-03-mysql-mariadb-0-4b-no-list-of-two-describers-design.md`](../specs/2026-12-03-mysql-mariadb-0-4b-no-list-of-two-describers-design.md).  **Closes:** T5, T6, T10, T14, and the binary `ConstantOf` of `DescriberRevisionGuardTests`.

**Goal:** the shared tool code and its tests hold no list of the two describers; the describers are registered in `ToolHost.CreateDescribers`, and a later describer is held to the capture rules, has its decisions printed by `replay`, can state a floor with a minor, and gets no PostgreSQL reading of its sample SQL, with no list to edit.

**Checked against the code on 2026-12-04 (`main` at `2bf79171`, after 0-2 and 0-4a merged).**  Every place the spec names is as it describes.  `PreparedReplay.DialectChoice` and `DescribeRequest.DialectChoice` are 0-4a's, as the spec expects.  The only test that held the released host's describers by dialect is `ToolHostTests.Create_RealHost_...`, which names the two; it does not range over `SqlDescribableDialects.All`, so `DescriberTests` gains that test.

**The scripts.**  The spec changes no script: `tools/record-fixtures.sh`, `tools/describe-end-to-end.sh` and `tools/pull-test-images.sh` keep their engine lists, which 0-5 shapes, and the new "Adding a describer" recipe names them at its step 9.

## Choices the spec left to the plan

- **Commit order.**  One commit, with the plan and the documents: each commit must pass `./pre-commit-validation.sh`, whose run reaches every engine's container tests for a change to shared tool code, and the areas are small.  The tasks below are built and tested in order.
- **The constants behind `DecisionEvents`.**  `DescriberEvents.TableMatch` (`table-match`), since both describers write it beside `DescriberEvents.TableMatchTail`; `PostgresEvents.WalkNode` (`walk.node`) and `PostgresEvents.WalkColumn` (`walk.column`).  The writers use them in place of their literals.
- **"Both describers" in comments.**  Left where it is true of the files this unit does not edit; reworded only in the files it edits where it names a list.

## Tasks

1. **`SampleSql`** (T5): `IndexPredicates` becomes `PostgresIndexPredicates`; `WithStandIns(text, nullTests, nullTest)` becomes `WithPostgresStandIns(text, nullTests)`, which owns `SubqueryOfNull`; `Build`'s switch on the engine moves to its end and returns the finished text.  `SampleSqlTests` pass unchanged.
2. **`ServerFloor`** (T6): tests first, `ServerFloorTests` with the rows of `DescriberSessionTests.IsBelow_...`, floor `8.4` against `8.0.36`, `8.4.0`, `8`, `9.0`, floor `10.11` against `10.6.18-MariaDB`, `11.4.2`, the recorded `18.6` and `17.0.5015.4` against `14`, a version too long for an `int`, `ToString`, and a constructor that refuses no part and a negative one.  Then `Describing/Describers/ServerFloor.cs`; `DescriberSession.IsBelow` goes; `PostgresSession` and `SqlServerSession` hold `Floor` and call `Floor.Excludes`; `DescriberSessionTests`' session holds a `ServerFloor`.
3. **Registration** (T10): `ToolHost.CreateDescribers()`, called by `ToolHost.Create` and `CliRun`; `DescriberRegistry.All`.  Tests: `All` in the order given; `CreateDescribers().All` has one describer for each dialect of `SqlDescribableDialects.All`; `CallRecordTests.Under` from `CreateDescribers().All`, and a theory that records are found under each registered describer's namespace.
4. **`ConstantOf`**: by reflection over `SidecarValues.Engine`'s constants; a theory over the engines that `DescriberRevisions` has an `int` constant of that name equal to `DescriberRevisions.Of(engine)`.
5. **Decision events** (T14): `IQueryDescriber.DecisionEvents`; the constants above; `PostgresDescriber` and `SqlServerDescriber` give theirs; the tests' `FakeDescriber` and `ThrowingDescriber` an empty list, `Probe` its inner's.  `ReplayLines(inner, output, verbose, engine, decisions)`; `ReplayCommand` passes `SqlDialectName.Canonical(prepared.DialectChoice.Dialect)` and `prepared.Describer.DecisionEvents`.  Tests: `ReplayLinesTests` with an engine and a list (a listed name of that engine prints, the same name of another engine does not, `--verbose` prints all); one test per describer of its `DecisionEvents`.  `ReplayTests` pass unchanged.
6. **Documents**: `docs/architecture/tool.md` ("The host", "Describing", the new "Adding a describer" before "Bug-report bundles"); `bundles.md` "What it prints"; `postgres-describer.md` "The describer contract"; `src/SqlSource.Tool/Describing/AGENTS.md` (registration, `Under`), no larger than today; the epic outline's row.
7. **Byte-identical check**: `git diff --stat origin/main` holds nothing under `tests/SqlSource.Tool.Tests/Fixtures/`, no `.sql.json` and no golden file.  Then `./format.sh`, `./pre-commit-validation.sh`, and `branch-review:review`.
