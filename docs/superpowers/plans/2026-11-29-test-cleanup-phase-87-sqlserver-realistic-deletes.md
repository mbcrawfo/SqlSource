# Test cleanup phase 87: SQL Server realistic corpus deletes Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Delete the two tests of `tests/DatabaseTests/SqlServer/Realistic` that the test review found covered by other tests of the realistic corpus, and the claim check that only the first of them still called.

**Architecture:** Test changes only.  No mutation scope runs these tests, so the guard is covers and run time: each removed test beside its named cover, read and confirmed, and the touched projects' run times before and after on one machine.

**Tech Stack:** C#, xUnit v3, Shouldly, Testcontainers (SQL Server).

**Spec:** `docs/superpowers/specs/2026-11-13-test-cleanup-phase-87-sqlserver-realistic-deletes-design.md`, under the epic `docs/superpowers/specs/2026-11-13-test-cleanup-epic-design.md` ("How a phase is done").

## Global Constraints

- Change only the tests the findings name, and the helpers only they used: the constant `CountActive` of `RealisticNullabilityOracleTests`, and `RealisticClaimChecks.ShouldBeItsClass` in `tests/SqlSource.Tool.Testing/Realistic/RealisticClaimChecks.cs`, whose other caller, PostgreSQL's twin, phase 84 deleted (#448).  `CountCustomers` stays: the alias test uses it.
- `.claude/skills/reviewing-test-quality/broad-tests.txt` already names the classes that run the corpus, as both findings' conditions say, so it is not changed.
- Every commit passes `./pre-commit-validation.sh`.
- The phase sets only its own row of the epic outline's table.

### Task 0: Check the findings and run the guard's "before" half

- [x] F-DatabaseTests.SqlServer-2-01 still holds.  `RealisticClaimsTests.Of_CaseWithModels_IsItsClass` calls `RealisticClaimChecks.ShouldBeItsClass(RealisticCases.Corpus, "category-tree-recursive", "CategoryTreeRecursiveMethod")`, which asserts only that `RealisticClaims.Of(corpus, corpus.ReadNamed(name)).TypeName` is `"CategoryTreeRecursiveMethod"`.  `RealisticModelsTests.MethodOf_Entry_IsTheMethodOfItsMethodsClaim` runs `RealisticModels.MethodOf` on the same case, which takes the same claim's `TypeName`, appends `Extensions`, resolves the type and asserts the declaring type is `CategoryTreeRecursiveMethodExtensions` and the method `ListCategoryTree`: only a type name of exactly `CategoryTreeRecursiveMethod` passes it.  After phase 84, `ShouldBeItsClass` had no other caller.
- [x] F-DatabaseTests.SqlServer-2-02 still holds.  `RealisticNullabilityOracleTests.RunAsync_Parameter_IsBoundToItsSample` binds a plain `varchar(10)` sample.  `RunAsync_SampleThatIsAnExpressionWithAComment_IsBound` binds a plain `datetime2(0)` sample through the same path of `RealisticSamples.Batch` and the oracle, with a filter pinned at 4 of the seed's 15 orders, and `RunAsync_AliasTypedParameter_IsDeclaredAsItsTypeAndBound` binds through the alias branch.  `CountActive` had no other reader.
- [x] No document but the plans and specs of `docs/superpowers/` names either test, `ShouldBeItsClass` or `CountActive` (`site/reference/repositories.md` has an unrelated `CountActive` of a generated interface).  The lines that name the classes, `tests/DatabaseTests/SqlServer/README.md` (7, 70, 80, 87) and `tests/DatabaseTests/SqlServer/Realistic/AGENTS.md` (5, 10), describe the no-server status, the body rule, the theory's and the fact's failures that stay, and the oracle's behaviours, binding among them, which the two remaining binding tests keep true.  The classes' comments stay true.
- [x] Run time of `dotnet test --project tests/DatabaseTests/SqlServer`: see "The guard's results".  `dotnet test --project tests/SqlSource.Tool.Testing` reports "No test projects were found.": the project is a library (`IsTestProject` false) with no tests of its own, so it has no run time.

### Task 1: Apply the findings

**Files:**
- Modify: `tests/DatabaseTests/SqlServer/Realistic/Generation/RealisticClaimsTests.cs`
- Modify: `tests/DatabaseTests/SqlServer/Realistic/Describer/RealisticNullabilityOracleTests.cs`
- Modify: `tests/SqlSource.Tool.Testing/Realistic/RealisticClaimChecks.cs`

- [x] **Step 1:** Delete `RealisticClaimsTests.Of_CaseWithModels_IsItsClass` (F-DatabaseTests.SqlServer-2-01) and `RealisticClaimChecks.ShouldBeItsClass`.
- [x] **Step 2:** Delete `RealisticNullabilityOracleTests.RunAsync_Parameter_IsBoundToItsSample` and its constant `CountActive` (F-DatabaseTests.SqlServer-2-02).
- [x] **Step 3:** Run time of `dotnet test --project tests/DatabaseTests/SqlServer`, on the same machine, and the floor images: `tests/DatabaseTests/SqlServer` on `SQLSOURCE_TESTS_SQLSERVER_IMAGE=mcr.microsoft.com/mssql/server:2017-CU31-GDR19-ubuntu-18.04`, and `tests/DatabaseTests/Postgres`, which compiles against the changed `RealisticClaimChecks`, on `SQLSOURCE_TESTS_POSTGRES_IMAGE=postgres:14.24`.
- [x] **Step 4:** Set the phase's row of the epic outline to `done`.
- [ ] **Step 5:** The pull request gives the change, each removed test beside its cover and the run times.

## The guard's results

| Finding | Test removed | Named cover |
|----|----|----|
| F-DatabaseTests.SqlServer-2-01 | `RealisticClaimsTests.Of_CaseWithModels_IsItsClass` | `tests/DatabaseTests/SqlServer/Realistic/Generation/RealisticModelsTests.cs`: `RealisticModelsTests.MethodOf_Entry_IsTheMethodOfItsMethodsClaim` |
| F-DatabaseTests.SqlServer-2-02 | `RealisticNullabilityOracleTests.RunAsync_Parameter_IsBoundToItsSample` | `tests/DatabaseTests/SqlServer/Realistic/Describer/RealisticNullabilityOracleTests.cs`: `RealisticNullabilityOracleTests.RunAsync_SampleThatIsAnExpressionWithAComment_IsBound`; `RealisticNullabilityOracleTests.RunAsync_AliasTypedParameter_IsDeclaredAsItsTypeAndBound` |

| Project | Run | Image | Tests (skipped) | Runs after a build |
|----|----|----|----|----|
| `tests/DatabaseTests/SqlServer` | Before | default | 2158 (76) | 7 m 4 s, 6 m 36 s, 6 m 36 s |
| `tests/DatabaseTests/SqlServer` | After | default | 2156 (76) | 5 m 8 s, 6 m 56 s, 6 m 31 s |
| `tests/DatabaseTests/SqlServer` | After | `mcr.microsoft.com/mssql/server:2017-CU31-GDR19-ubuntu-18.04` | 2156 (135) | 4 m 57 s |
| `tests/DatabaseTests/Postgres` | After | `postgres:14.24` | 2210 (111) | 1 m 26 s |
| `tests/SqlSource.Tool.Testing` | Before and after | none | no test project | none |

Every run passed.  One removed test needs no server and the other runs one short query on the shared container, so the difference is noise: another phase's SQL Server tests shared the machine during the first "before" run, and other sessions' builds during the rest.
