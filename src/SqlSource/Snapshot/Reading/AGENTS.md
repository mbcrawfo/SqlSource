# AGENTS.md - src/SqlSource/Snapshot/Reading

- **The reader never throws.**  Never hand a `SidecarCursor` a text the grammar pass has not passed, and keep a file the tool wrote tokenized twice and no more.  `Read_MistakeInAnArrayBeforeTheEngine_IsFound` in `tests/SqlSource.Tests/Snapshot/Reading/SidecarReaderTests.cs` and `Read_ReorderedFileCutShortOrDamagedAnywhere_ReturnsOneOfItsThreeStates` in `SidecarReaderRobustnessTests.cs` beside it hold the path no file of the tool takes.  See [reading a sidecar](../../../../docs/architecture/generator.md#reading-a-sidecar).

> Maintenance: this file names specific files, folders, types and members.  If you rename, move, or remove them, update this file in the same commit.
