# TD-0138 and TD-0135 item 13: the allocation tests' SQL and their repetition

**Goal:** the hand-written SQL constants of `tests/DatabaseTests/QueryMethodAllocation` equal the kept text of the queries they stand for, and a check that CI runs keeps them equal (TD-0138).  The allocation tests stop writing their two calls twice, `Allocations` stops repeating its assertion lines, and the PostgreSQL tests stop opening with the same four lines (TD-0135 item 13).

**Spec:** `docs/tech-debt/TD-0138-allocation-tests-compare-against-sql-the-generator-no-longer-sends.md`, and item 13 with the proposed fix of `docs/tech-debt/TD-0135-duplicated-test-code-and-tests-that-check-less-than-they-said.md`.

## Where the code differs from the spec

- A test project compiles no `.cs` file of another project (`tests/AGENTS.md`), so the check cannot link the constants into a CI project.  It reads the allocation project's source with Roslyn at run time instead, as `RowBufferByHandTests` reads `RowBufferByHand.cs`.
- A constant stands for several queries: `NumbersSql` is the SQL of every numbers query that a test measures.  So each constant names every query whose generated method its hand-written methods are measured against, not one.

## Task 1: the constants and their check (TD-0138)

1. Add `SqlOfAttribute(string path, params string[] queries)` to the allocation project: the path of the linked `.sql` file from the project's folder, and the queries.
2. Put it on each of the ten SQL constants of `Postgres/AllocationTests.cs` and `SqlServer/AllocationTests.cs`, naming every query, `Sync` and `Unpooled` copies included, that the tests measure against the hand-written methods that send the constant.
3. Add `tests/SqlSource.Repository.Tests/Parsing/AllocationSqlTests.cs`: it parses each `.cs` file of the allocation project, finds every `const string` field whose name ends in `Sql`, fails on one with no `SqlOf`, evaluates the initializer (string literals and `+`), parses the named `.sql` file with `SqlFileParser` under the engine's dialect, and compares the constant with the concatenated literal segments of each named query, failing on a token segment.
4. Run it, and copy the kept text into the eight constants that differ.  Correct the comments that call the text "as the generated method sends it".
5. Add the rule to `QueryMethodAllocation/AGENTS.md`, and the check to `README.md` of the folder.
6. Resolve TD-0138: delete its file and its row.

## Task 2: the repetition (TD-0135 item 13)

1. Give each of the four `Allocations` measure methods a `check` parameter, `Action<TResult>` with `TGenerated : TResult` and `TByHand : TResult`, which it applies to one call of each method before it measures, and move the three assertion lines into one private method.
2. Make every allocation test pass its check instead of calling each method itself first.  Where a test compared the hand-written result with the generated one, it checks both against the expected rows, written out from the seed.  A stream's check is the sum of the ids that its measured call returns (owner question Q1).
3. Give each test class its connection as a field, created by the constructor and disposed by `DisposeAsync`, so that a test opens with its token and `InStateAsync` (or `InState`) alone.
4. Update the folder's `README.md` and `AGENTS.md` where they describe the tests, and remove item 13 from TD-0135's file without renumbering the others.

## Validation

`./format.sh`, `./pre-commit-validation.sh`, then the allocation project on both engines by the commands of its `README.md`, since only the nightly jobs run it.
