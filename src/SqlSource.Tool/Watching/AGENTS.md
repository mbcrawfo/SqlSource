# AGENTS.md - src/SqlSource.Tool/Watching

How a watch works: [watch mode](../../../docs/architecture/tool.md#watch-mode).

- **What is ignored is decided twice**: by `WatchSet.IsIgnored`, and by `PollingFolderWatcher`, which lists nothing under `bin`, `obj` or `.git` but a `project.assets.json` at any depth below `obj`, outside a `bin` or `.git` folder.  A change to one is a change to both.  The run's `.env` file passes both wherever it is: `WatchSet` watches its folder alone and lets it through.

> Maintenance: this file names specific files, folders, types and members.  If you rename, move, or remove them, update this file in the same commit.
