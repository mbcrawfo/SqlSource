# TD-0134 rolled-back transaction summary Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The generated XML summary of `TransactionRolledBackException` names both causes, an exception the method threw or a database error, and names a collection method's `CollectionItemException` as an inner exception, as the manual does, and TD-0134 is resolved.

**Architecture:** The summary is text of the exceptions' template in `ExceptionSource.cs`, emitted into every project's exceptions file and so into every golden file of the query-method corpus.  The constructor's `innerException` parameter doc says the same wrong thing ("the exception that the method threw") and is corrected with it.  The exception's message ("rolled back by an error that the query raised after the inner exception was thrown") is true of both causes and stays.

**Tech Stack:** C#, xUnit, the golden corpus (`SQLSOURCE_UPDATE_GOLDEN=1`).

**Spec:** `docs/tech-debt/TD-0134-generated-summary-of-a-rolled-back-transaction-leaves-out-a-database-error.md`

## Where the code differs from the spec

- The spec counts 77 files "under `tests/` and `examples/`".  The 77 are all golden files of `tests/SqlSource.Tests/Generator/Golden/`; the example projects commit no generated output, so nothing in `examples/` changes.
- `site/reference/exceptions.md` already names both causes and needs no change.

## Global Constraints

- Change the template's doc comments in `ExceptionSource.cs`, and in `ExecutionCapabilityWriter.cs` only the `<exception>` text of a collection method (the owner chose this in review finding R1-F1; unit td132-gen otherwise owns that file).
- Write the golden files with `SQLSOURCE_UPDATE_GOLDEN=1` on `tests/SqlSource.Tests` alone, then run the corpus again without it.
- Resolving the item follows `docs/tech-debt/AGENTS.md`: delete the item file, remove its row from `docs/tech-debt/README.md`, remove every `TD-0134` reference.  It has no `site/` limit.

## Review Focus

- Every golden diff is the summary and parameter lines alone.
- The new wording agrees with the method's `<exception>` doc and the manual's section `transaction-rolled-back`.

---

### Task 1: Correct the template, rewrite the golden files, and resolve TD-0134

**Files:**
- Modify: `src/SqlSource/Generation/Exceptions/ExceptionSource.cs` (the summary of `TransactionRolledBackException` and its `innerException` parameter)
- Modify: `src/SqlSource/Generation/Emitting/QueryMethods/ExecutionCapabilityWriter.cs` (`AppendDocumentation`: a collection method's `<exception>` text names the `CollectionItemException`)
- Modify: `tests/SqlSource.Tests/Generation/Emitting/QueryMethods/BatchMethodWriterTests.cs` (the collection method's `<exception>` text)
- Modify: `tests/SqlSource.Tests/Generator/Golden/**/*.txt` (written by the corpus)
- Delete: `docs/tech-debt/TD-0134-generated-summary-of-a-rolled-back-transaction-leaves-out-a-database-error.md`
- Modify: `docs/tech-debt/README.md` (remove the row)
- Modify: `docs/architecture/generator.md` (the exceptions section names every inner exception)

- [ ] **Step 1:** Rewrite the summary to say the method threw an exception of its own or reached a database error, then an error of the rest of its query rolled the transaction back, and that its inner exception is the method's own exception, the database's error or, for a collection method, the `CollectionItemException` of an item's error, as `site/reference/exceptions.md` says.  Rewrite the parameter doc to name the same three.  In `ExecutionCapabilityWriter.AppendDocumentation`, a collection method's `<exception>` text for the check after a database error says that for an item's error the inner exception is the `CollectionItemException` that holds it; a query method's text stays.
- [ ] **Step 2:** Run `SQLSOURCE_UPDATE_GOLDEN=1 dotnet test --project tests/SqlSource.Tests -- --filter-class "SqlSource.Tests.Generator.QueryMethodCorpusTests"`, then the same without the variable, and see it pass.
- [ ] **Step 3:** Read the golden diff: only the changed doc lines.
- [ ] **Step 4:** Delete the item file and its row; `git grep TD-0134` finds nothing.
- [ ] **Step 5:** `./format.sh`, `./pre-commit-validation.sh`, commit.
