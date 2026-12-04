# AGENTS.md - site/reference/databases

- **Every database folder has the same five file names**: `index.md`, `nullability.md`, `types.md`, `libraries.md` and `query-methods.md`.  `SiteStructureTests` fails on a folder that differs.  The headings and anchors inside may differ, since two databases need not have the same features.  A database with no library support has a short `libraries.md` that says so.
- **A page of a database's folder states only what is true of that database.**  What is true of every database is on a page outside the folders, and the database's page links it.
- **A database that can be described gets a folder, and its row of `index.md#database-support` says Yes.**  It also gets a tab in every tab group of the site that names a database, a `README.md` note to the owner and an example project; `SiteStructureTests` fails on a missing folder or tab, and a reviewer holds the rest.  A database that cannot is a row of that table, is covered by `other.md`, and gets no folder.

> Maintenance: this file names specific files and folders.  If you rename, move, or remove them, update this file in the same commit.
