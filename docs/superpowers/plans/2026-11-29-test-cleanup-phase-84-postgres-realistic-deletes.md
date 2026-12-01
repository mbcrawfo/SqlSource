# Test cleanup phase 84: PostgreSQL realistic corpus deletes Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Delete the one test of `tests/DatabaseTests/Postgres/Realistic` that the test review found covered by other tests of the realistic corpus and of the tool.

**Architecture:** Test changes only.  No mutation scope runs these tests, so the guard is covers and run time: the removed test beside its named cover, read and confirmed, and the project's run time before and after on one machine.

**Tech Stack:** C#, xUnit v3, Shouldly, Testcontainers (PostgreSQL).

**Spec:** `docs/superpowers/specs/2026-11-13-test-cleanup-phase-84-postgres-realistic-deletes-design.md`, under the epic `docs/superpowers/specs/2026-11-13-test-cleanup-epic-design.md` ("How a phase is done").

## Global Constraints

- Change only the test the finding names.  Its helper, `RealisticClaimChecks.ShouldBeItsClass` in `tests/SqlSource.Tool.Testing/Realistic/RealisticClaimChecks.cs`, stays: SQL Server's twin of the test still calls it, and phase 87 removes both.
- `.claude/skills/reviewing-test-quality/broad-tests.txt` already names the classes that run the corpus, as the finding's condition says, so it is not changed.
- Every commit passes `./pre-commit-validation.sh`.
- The phase sets only its own row of the epic outline's table.

### Task 0: Check the finding and run the guard's "before" half

- [x] F-DatabaseTests.Postgres-2-01 still holds.  `RealisticClaimsTests.Of_CaseWithModels_IsItsClass` calls `RealisticClaimChecks.ShouldBeItsClass(RealisticCases.Corpus, "cte-chain", "CteChainMethod")`, which asserts only that `RealisticClaims.Of(corpus, corpus.ReadNamed("cte-chain")).TypeName` is `"CteChainMethod"`.  `RealisticModelsTests.MethodOf_Entry_IsTheMethodOfItsMethodsClaim` runs `RealisticModels.MethodOf` on the same case, which calls the same `RealisticClaims.Of(corpus, found)`, resolves `claim.TypeName + "Extensions"` by `Assembly.GetType` in the models' namespace, and asserts the declaring type is `CteChainMethodExtensions` and the method `ListCustomerLifetimeValue`: only a type name of exactly `CteChainMethod` passes it.  `SqlSource.Tool.Tests.Realistic.RealisticClaimsTests.Parse_ClassWithPathAttribute_IsItsClaim` tests the reading of a class's name from its attribute.
- [x] No document but the plans and specs of `docs/superpowers/` names the test or `ShouldBeItsClass`.  The lines that name `RealisticClaimsTests`, `tests/DatabaseTests/Postgres/README.md` (7, 79, 86) and `tests/DatabaseTests/Postgres/Realistic/AGENTS.md` (5, 10), describe its no-server status, its body rule and the failures of its theory and fact that stay, so they stay true.  The class's comment names `MethodOf_Entry_IsTheMethodOfItsMethodsClaim` as the pin of the claim's output, which stays true.
- [x] Run time of `dotnet test --project tests/DatabaseTests/Postgres`: see "The guard's results".

### Task 1: Apply the finding

**Files:**
- Modify: `tests/DatabaseTests/Postgres/Realistic/Generation/RealisticClaimsTests.cs`

- [x] **Step 1:** Delete `RealisticClaimsTests.Of_CaseWithModels_IsItsClass` (F-DatabaseTests.Postgres-2-01).  It has no comment of its own.
- [x] **Step 2:** Run time of `dotnet test --project tests/DatabaseTests/Postgres`, on the same machine, and the project on the floor image, `SQLSOURCE_TESTS_POSTGRES_IMAGE=postgres:14.24`.  `tests/DatabaseTests/SqlServer` is not touched, so its floor run is not needed.
- [x] **Step 3:** Set the phase's row of the epic outline to `done`.
- [ ] **Step 4:** The pull request gives the change, the removed test beside its cover and the run times.

## The guard's results

| Finding | Test removed | Named cover |
|----|----|----|
| F-DatabaseTests.Postgres-2-01 | `RealisticClaimsTests.Of_CaseWithModels_IsItsClass` | `tests/DatabaseTests/Postgres/Realistic/Generation/RealisticModelsTests.cs`: `RealisticModelsTests.MethodOf_Entry_IsTheMethodOfItsMethodsClaim`; `tests/SqlSource.Tool.Tests/Realistic/RealisticClaimsTests.cs`: `RealisticClaimsTests.Parse_ClassWithPathAttribute_IsItsClaim` |

| Run | Image | Tests | Runs after a build |
|----|----|----|----|
| Before | default | 2215 | 1 m 48 s, 1 m 49 s, 1 m 51 s |
| After | default | 2214 | 2 m 10 s, 1 m 40 s, 1 m 32 s |
| After | `postgres:14.24` | 2214 | 1 m 25 s |

Every run passed.  The removed test took 0.022 s and needs no server, so the difference is noise: other sessions' builds and test runs shared the machine during both halves, and the first "after" run's 2 m 10 s is one of them.
