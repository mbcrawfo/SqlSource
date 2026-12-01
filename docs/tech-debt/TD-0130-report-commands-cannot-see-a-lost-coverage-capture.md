# TD-0130: Report commands cannot see a lost coverage capture

## Problem

[`tools/mutation-test.sh`](../../tools/mutation-test.sh) fails a run in [two cases](../../tools/README.md#when-the-test-host-crashes): Stryker logged that it could not capture what a test covers, or more than 6% of the tested mutants are `RuntimeError`.  The commands `compare`, `condense` and `kills` of [`tools/MutationReport`](../../tools/MutationReport/Cli.cs) refuse a report of the second case by themselves.  They read the report alone, which does not say that a capture was lost, so they take a report of the first case with few `RuntimeError` mutants for a good one.

## Why it exists

The only trace of a lost capture is a line of Stryker's log, and the commands are given reports.  The owner chose to refuse what a report shows and to record the rest.

## Impact

Low.  The script fails such a run, and `measure.sh` then writes the file `failed` in its scope's folder, which `condense` refuses.  What is left is `compare` and `kills` on any report of such a run, whatever the run exited with, and `condense` on a scope's folder with no file `failed`: one that the script filled without `measure.sh`, one measured before the script had the check, or one made without the script.  In such a run Stryker does not know what the test of the lost capture reaches and runs it against every mutant, so each mutant it ends the host on is `RuntimeError` whatever the other tests find.

## Proposed fix

Have the three commands look for `stryker.log` in the folder above the report's `reports/`, and in its `static/`, with `HostCrashes.LostCapture` as `crashes` does, and refuse the report when either holds it.  A report with no log beside it, as one that was moved, stays allowed.

## Trigger

A comparison or a test review that relied on the report of a run that lost a capture.
