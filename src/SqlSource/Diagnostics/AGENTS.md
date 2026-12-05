# AGENTS.md - src/SqlSource/Diagnostics

Before changing how a diagnostic travels or where it is reported, read [diagnostics](../../../docs/architecture/generator.md#diagnostics).

- **Every diagnostic is an error tagged `NotConfigurable` unless its descriptor says why a project may configure it, as a warning or as information; `SqlDiagnosticsTests` lists those by id.**  Each takes its category and the start of its help link from `SqlDiagnostics.Category` and `SqlDiagnostics.HelpLinkBase`.
- **Adding, removing or changing one touches four places:** the descriptor and the `All` of its class; `AnalyzerReleases.Unshipped.md`, which the build checks (rules RS2000 to RS2008); `site/diagnostics.md` and its id in the table of areas of `site/reference/errors.md`, which tests check, and in the lists of `site/reference/errors.md` that `site/reference/AGENTS.md` names; and, for a parser error or warning, `SqlDiagnostics.ForParseError`.
- **Never remove or renumber an id that a release has shipped** without recording it under `### Removed Rules` in `AnalyzerReleases.Unshipped.md`.  `AnalyzerReleases.Shipped.md` says what has shipped.
- **Write each `new DiagnosticDescriptor(...)` out in full, with a literal id.**  The release-tracking analyzer reads the arguments, and a helper that builds descriptors hides them from it.
- **An id below 100 is about the type or the project, one from 101 about a `.sql` file, and one from 200 about the snapshot or the tool** (`tests/SqlSource.Tests/Diagnostics/ToolDiagnosticsTests.cs` holds the tool's).
- **`SQLSRC200` to `SQLSRC301` are taken.**

## Diagnostics with no position

- **`SQLSRC022`, `SQLSRC023`, `SQLSRC038`, `SQLSRC247`, `SQLSRC248`, `SQLSRC267`, `SQLSRC268`, `SQLSRC273` and `SQLSRC282` have no position**, so they are reported with `Location.None` in an output step and never travel as a `DiagnosticInfo`.

> Maintenance: this file names specific files, folders, types and members.  If you rename, move, or remove them, update this file in the same commit.
