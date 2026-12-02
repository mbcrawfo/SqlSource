# TD-0137 - The test of a relative root passes an absolute one on Windows CI

## Problem

The maintainability review of 2026-12-02 found that `RunAsync_RootGivenFromTheWorkingFolder_FindsTheTimesOfItsTests` of [`tests/SqlSource.Repository.Tests/MutationReport/CondenserTests.cs`](../../tests/SqlSource.Repository.Tests/MutationReport/CondenserTests.cs) passes `Path.GetRelativePath(Directory.GetCurrentDirectory(), _root)`, where the root is under the system's temporary folder.  When the working folder and the temporary folder are on different drives, as on GitHub's Windows runners, `GetRelativePath` returns the absolute path.

## Why it exists

The test was written where both folders share a drive, as on Linux and macOS.

## Impact

Low.  On Windows CI the test passes without giving `Condenser` a relative root, so a fault in how it resolves one is caught only on the other systems.

## Proposed fix

Make the test's root under the working folder, so the path is relative on every system, or skip when `Path.IsPathRooted` of the path it would pass.

## Trigger

A change to how `Condenser` resolves its root.
