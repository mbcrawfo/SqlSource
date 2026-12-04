# AGENTS.md - site/reference

- **One section defines each written name**: a settings-file key, a marker, a generator parameter, an attribute property, an MSBuild property, a command, an option, an environment variable.  The section is on the page of the thing the name changes, and every other page links it.
- **A setting's section is anchored `setting-<name>`** and holds, in this order: an example, the values, the default, the places it can be written, what is special about its precedence, and its errors.
- **A new setting, as a settings-file key or a marker, gets a row in the matrix of `settings.md`, and a marker a row in the marker index of `sql-files.md`**; `SettingsReferenceTests` fails on a missing one.
- **A new generator parameter goes in `generator-parameters.md` and the section of `SQLSRC109` in `diagnostics.md`**; `SettingsReferenceTests` and `DiagnosticsDocumentTests` fail on a missing one.
- **A new MSBuild property gets its section, a row in `msbuild.md#properties` and in the matrix, and its name in the list of `SettingsReferenceTests`**, which checks it once listed; a reviewer holds it otherwise.
- **A new attribute, or a property of one, goes in `attributes.md`**; a reviewer holds it.
- **A new command, option, environment variable or exit code goes in `cli.md`.**  `CliReferenceTests` fails on a missing command, option or `SQLSOURCE_` variable; a reviewer holds an exit code and another variable.
- **A new dialect gets its rows in `dialects.md` and `databases/index.md`, and the section of `SQLSRC019` in `diagnostics.md`**; a reviewer holds them.
- **A section opens with an example**, then the rules.
- **Reference states rules, not how-to.**  A procedure is a guide; link it.
- **A section stands alone.**  It names its subject, and links what it relies on, since the reader has not read the sections above it.
- **`errors.md` holds how errors are reported and the areas with their ids**, and no section of one error.
- **A new diagnostic gets its place on `errors.md`**: its area under `#errors-by-area`, its row of `#who-reports`, `#severity` when it is a warning or information, and `#where-an-error-is-reported` when it has no file and line.  No test checks the last three.

> Maintenance: this file names specific files and folders.  If you rename, move, or remove them, update this file in the same commit.
