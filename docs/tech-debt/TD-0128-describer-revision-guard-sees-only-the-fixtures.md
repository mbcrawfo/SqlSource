# TD-0128: The describer revision guard sees only the fixtures

## Problem

[`DescriberRevisionGuardTests`](../../tests/SqlSource.Tool.Tests/Describing/DescriberRevisionGuardTests.cs) fingerprints each fixture case's `expected.json` and fails when one changes without a raised revision or a recorded reason.  A change to what a describer writes for a query that no fixture case shows changes no fingerprint, so it passes the guard and an old entry stays current when it should not.

## Why it exists

The fixtures are the only record of what a describer writes that the tests can compare without a database, and a guard that runs a describer on every query of the repository would be slow and need a server.  The owner chose a guard over the fixtures.

## Impact

Low.  A describer change that no case shows is rare, since each kind of query has a case, and the failure is an old entry that users keep until their query changes.

## Proposed fix

Add a fixture case for each shape of query the describer writes differently, so that a change to it shows, and record in each describer's `AGENTS.md` that a new shape of output gets a case.

## Trigger

A describer change that needed a new revision and passed the guard, or a new kind of entry that no case covers.
