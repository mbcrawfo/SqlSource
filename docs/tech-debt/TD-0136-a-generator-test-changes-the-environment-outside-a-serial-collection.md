# TD-0136 - A test of `SqlSource.Tests` changes the environment outside a serial collection

## Problem

The maintainability review of 2026-12-02 found that `CrashFolder_VariableSet_IsTheFolderItNames` of [`tests/SqlSource.Tests/TestHarness/SqlServerStartTests.cs`](../../tests/SqlSource.Tests/TestHarness/SqlServerStartTests.cs) sets `SQLSOURCE_TESTS_SQLSERVER_CRASHES` on the test process and puts it back afterwards.  `SqlSource.Tests` runs its classes in parallel and has no collection that runs alone, unlike `ChangesTheEnvironment` of `SqlSource.Tool.Tests`, whose `AGENTS.md` requires one for such a test.

## Why it exists

The only other readers of the variable are tests of the same class, which xUnit runs one after another, so nothing races today.

## Impact

Low.  CI sets this variable (`.github/workflows/build.yml` and `nightly.yml`), so a test of another class that comes to read it could see the test's value now and then, and fail only on some runs.

## Proposed fix

Add a `ChangesTheEnvironment` collection with `DisableParallelization = true` to `SqlSource.Tests`, and put this test, in a class of its own, in it.

## Trigger

A second reader of the variable, or another test of `SqlSource.Tests` that changes the environment.
