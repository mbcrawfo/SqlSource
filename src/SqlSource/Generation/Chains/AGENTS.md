# AGENTS.md - src/SqlSource/Generation/Chains

See [settings files](../../../../docs/architecture/generator.md#settings-files).

- **A chain is built only here, for the generator and the `sqlsource` tool alike**: a file is read by `ListedSettingsFile.Read` and the chains by `SettingsFileSet.Of`.  A second builder would let a build and the tool give one folder different settings.
- **Never resolve a chain by a pass over the files.**  `SettingsFileSet.Of` computes each file's chain once, and `ChainOf` allocates nothing, which `SettingsFileSetTests` holds.
- **What a side reports is `SettingsFileSides.Reports` alone.**

## The build's folders

- **Which compile paths reach nothing is `BuildFolders.ReachingPaths` alone**, for the generator and, from a manifest, the tool.  See [which files are checked](../../../../docs/architecture/generator.md#which-files-are-checked).

> Maintenance: this file names specific files, folders, types and members.  If you rename, move, or remove them, update this file in the same commit.
