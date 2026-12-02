# AGENTS.md - tests/SqlSource.Tests/Parsing/Templating

- **`Cases/` holds the templater's fidelity cases, which `TemplatingCorpus.cs` reads from the repository, and no query**: `SqlSource.Tests.csproj` removes them from `AdditionalFiles`, so moving or renaming the folder changes that file, `.gitattributes`, `.editorconfig`, `.sqlfluffignore`, `TemplatingCorpus.cs` and `docs/architecture/templater.md` together.
- **A case is read with its own line endings**: `Cases/CrlfLineEndings.sql` keeps CRLF through lines of its own in `.gitattributes` and `.editorconfig`, and a new case whose endings are not LF needs such lines too, or git rewrites it.
- **A new, renamed or removed case changes `src/sqlfluff-templater-sqlsource/tests/corpus/cases/`**: run `TemplatingCorpusTests` with `SQLSOURCE_UPDATE_TEMPLATER_CORPUS=1` ([the corpus](../../../README.md#the-templaters-corpus)).

> Maintenance: this file names specific files and folders.  If you rename, move, or remove them, update this file in the same commit.
