# AGENTS.md - tests/SqlSource.Tests

- **A hand-built entry lists its query's parameters as the tool writes them**: each as the SQL spells it, in the order of the SQL, numbered from 0.  `Sidecars.Of` of `tests/SqlSource.Testing/Generator/` fails a current entry that does not; a test of a sidecar a person edited writes it with `Sidecars.HandEdited` and says why in a comment.  A test that hands an entry straight to a step, as `Generation/Types/QueryTyperTests.cs` does, writes its SQL to match.
- **A test that holds an exact number of bytes for a call that rents from `ArrayPool<T>.Shared` measures it with `PooledAllocations.Of`**, the least of a few measures: a gen-2 collection under memory pressure empties the pool, and the next call allocates its arrays again ([why](PooledAllocations.cs)).  A budget with room may keep its own measure, unless it subtracts one measure from another.
- **A budget on what one input adds over another takes the median of paired differences, `PairedAllocations.Added`**: tier-up moves what the code allocates in steps, down and in Release partly back up, and a step that falls between two measures skews their difference.
- **A new or renamed folder directly under this project, or a renamed namespace or class that a filter of `.claude/skills/reviewing-test-quality/scopes.txt` or a line of its `broad-tests.txt` names, changes those files in the same commit**, or `SkillDataTests` of `tests/SqlSource.Repository.Tests` fails.
- **A test that changes the environment of the test process is in the collection `ChangesTheEnvironment`**, which runs alone, and puts back what it changed.
- **The project runs without concurrent garbage collection**, which makes the count of a thread's allocations wrong ([why](SqlSource.Tests.csproj)).

> Maintenance: this file names specific files and folders.  If you rename, move, or remove them, update this file in the same commit.
