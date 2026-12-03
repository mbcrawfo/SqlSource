# AGENTS.md - tests/SqlSource.Tool.Tests/Fixtures/Bundles

- **`tools/check-package-install.sh` replays `postgres/select-left-join` with the packed tool**, so moving, renaming or changing that case changes the script and `needs_packages` of `pre-commit-validation.sh` in the same commit.

> Maintenance: this file names specific files, folders, types and members.  If you rename, move, or remove them, update this file in the same commit.
