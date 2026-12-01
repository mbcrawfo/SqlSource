# TD-0129 - The sidecar reader's allocation test fails now and then

## Problem

`Read_EntriesWithoutADescriberRevision_AllocateNoMoreThanEntriesWithOne` of [`SidecarReaderAllocationTests`](../../tests/SqlSource.Tests/Snapshot/Reading/SidecarReaderAllocationTests.cs) measures what 20 reads of one text allocate, then what 20 reads of another do, once each, and holds the difference of the two, per read, below 64 bytes.  It failed once in a full local run of `./pre-commit-validation.sh`, with 150 bytes, on a branch and a merge that changed nothing it reads.  The next full run of the same tree passed, and so did six runs of the class alone.

## Why it exists

The test takes one measure of each text, so anything that adds to one of them and not to the other, in one run, is in the difference.  What added the 86 bytes over the limit is not known: 150 bytes a read is 3,000 bytes in the one measure, the work of another thread is not in `GC.GetAllocatedBytesForCurrentThread`, and the reader rents from no array pool.  A change of the reader's compiled code during the measure, which the 20 reads before it may not have finished bringing about, is the likely cause.  It was found by a branch that has nothing to do with the reader, which records it rather than change a measure it cannot show to be right.

## Impact

Low.  A pull request's `ci` job or a local validation fails for no fault of its change, and passes when it is run again.

## Proposed fix

Take the least of several measures of each text, as [`PooledAllocations.Of`](../../tests/SqlSource.Tests/PooledAllocations.cs) does, after enough reads for the compiled code to settle, and compare the two.  Measure it as [the rules of flaky tests](../../tests/AGENTS.md) say, on its leg of CI's `test` matrix with `--coverage` and alone, and say in the test's comment how.  An allocation that the reader makes of its own for a keyless entry is in every measure, so the limit stays as it is.  `Read_UsersExample_AllocatesWithinItsBudget` shares the measure and takes the same change.

## Trigger

The test fails again, or a change to `SidecarReader` or to its allocation tests.
