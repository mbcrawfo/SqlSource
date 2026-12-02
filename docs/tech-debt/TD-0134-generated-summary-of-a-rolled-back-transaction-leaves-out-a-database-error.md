# TD-0134 - The generated summary of `TransactionRolledBackException` leaves out a database error

## Problem

The maintainability review of 2026-12-02 found that the XML summary the generator writes for `TransactionRolledBackException`, in the template of [`ExceptionSource.cs`](../../src/SqlSource/Generation/Exceptions/ExceptionSource.cs), says that the method threw an exception of its own and that the inner exception is the method's own.  But on SQL Server a reading method given a transaction also throws it after a database error: [`ExecutionCapabilityWriter.AppendDatabaseErrorCheck`](../../src/SqlSource/Generation/Emitting/QueryMethods/ExecutionCapabilityWriter.cs) catches the `DbException` and throws `new TransactionRolledBackException(queryName, exception)`, so the inner exception is the database's error.  The method's own `<exception>` doc names both causes, and so does [the manual](../../site/reference/exceptions.md#transaction-rolled-back).

## Why it exists

The summary was written before the database-error check was added, and it is generated text: correcting it changes the exceptions' file of every project, and the golden files and examples that hold it, 77 files under `tests/` and `examples/`.  The review records it rather than change generated output.

## Impact

Low.  A user who reads the type's summary in an editor learns only one of the two causes.  The method's doc and the manual give both, so the manual has no limit for it.

## Proposed fix

Name both causes in the summary, as the method's `<exception>` doc does: an exception the method threw, or a database error, after which the transaction was rolled back.  Then rewrite the golden files with the generator's update variable, and the examples' generated output.

## Trigger

The next change to the exceptions' template.
