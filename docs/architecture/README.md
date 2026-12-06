# Architecture

These pages explain how SqlSource's code works and how its parts hand work to each other, for a developer who needs to understand a component before changing it.  What a user writes and sees is in [the manual](../../site/index.md), and the rules for editing a folder's code are in the `AGENTS.md` beside it.

## Components

SqlSource ships two NuGet packages, and a Python package beside them.

- **`SqlSource`** is the generator.  Its assembly, built from `src/SqlSource`, targets `netstandard2.0` because the C# compiler loads it.  It holds `SqlSourceGenerator`, an `IIncrementalGenerator`, and no analyzer.  The package also carries `src/SqlSource/build/SqlSource.props` and `src/SqlSource/build/SqlSource.targets`, which NuGet imports into every project that references it, and `src/SqlSource/build/SqlSource.AfterSdk.targets`, which the props have the SDK import after its own targets: they hand the project's `.sql` files and settings files to the compiler, hold the target `SqlSourceWriteManifest`, which writes the manifest, and run the tool before the compiler in the online build.  `src/SqlSource/buildMultiTargeting/SqlSource.targets`, which NuGet imports into the outer build of a project with several target frameworks, runs it there before the inner builds.
- **`SqlSource.Tool`** is the `sqlsource` command, packed as a .NET tool.  Its assembly, built from `src/SqlSource.Tool`, targets `net8.0` and has three commands: `describe`, which asks a database about each query and writes the query's sidecar, `diagnose`, which describes one query again and writes a bug-report bundle of it, renamed so that it may be posted, and `replay`, which runs the pipeline from a bundle with no database.  The tool's package carries the generator assembly too, since the tool runs the generator's code.
- **`sqlfluff-templater-sqlsource`** is the `sqlsource` templater of sqlfluff, a Python package built from `src/sqlfluff-templater-sqlsource` and published to PyPI with each release.  It holds a port of the part of the parser it needs, tested against a corpus that the C# parser writes, and calls no .NET.

## How a query flows

```mermaid
flowchart LR
    subgraph project["A project that uses SqlSource"]
        sql[".sql files"]
        attribute["[SqlSourceGenerate] types"]
    end
    sql --> generator["Generator"]
    attribute --> generator
    generator --> code["Constants, token methods, models and query methods"]
    project -->|"dotnet msbuild runs SqlSourceWriteManifest"| manifest["Manifest"]
    manifest --> tool["sqlsource describe"]
    sql -->|"listed in the manifest"| tool
    attribute -->|"read as syntax"| tool
    tool -->|"describes against"| database[("Database")]
    tool --> sidecar[".sql.json sidecar"]
    sidecar -->|"checked and read"| generator
```

In a build, the compiler gives the generator the project's `.sql` files, their sidecars and its settings files as additional files, five MSBuild properties, `SqlSourceBuildFolders`, which names the folders the build writes into and the NuGet package folders, `SqlSourceTransitivePackageAssemblies`, which names the referenced assemblies that only a package the project does not reference itself brings, `SqlSourcePublicExceptions`, which makes the exceptions of the query methods public, `SqlSourceRepositoryInterfaces`, which turns off the repositories' interfaces, and `SqlSourceUnreleasedEngines`, the switch for the engines not yet released, which phase 6 of the MySQL and MariaDB epic removes, and the types that carry `[SqlSourceGenerate]`, an attribute the generator itself adds to the compilation.  The generator parses each file that a type claims and writes the type's file: a constant for each query whose output is `Sql` or `Models`, or a method for such a query that has tokens.  It also reads the sidecar of each claimed file, and reports a query that needs an entry and has no current one, as [sidecars](generator.md#sidecars) describes.  From each entry that passed the checks it gives the query's parameters and columns their C# types, and writes the query's models, once for each full name across the project, as [models](generator.md#models) describes.  For each query whose output is `Methods` or `Repository` and that has what it needs, it writes a method that runs the query, in place of its constant, in a file of the type's methods: under `Methods` a static or extension method that takes the connection, and under `Repository` an instance method of the type that gets its connection from the member that `ConnectionResolver` chose, beside the type's interface of those methods, as [query methods](generator.md#query-methods) describes, and reads and binds a type that a type override, a column type or a marker chose through the project's [converters](generator.md#converters).

Outside a build, `sqlsource describe` finds the run unit and evaluates its projects with `dotnet msbuild`, which runs `SqlSourceWriteManifest`.  It finds `[SqlSourceGenerate]` in a manifest's `Compile` files by syntax, with `AttributeReader`, and reads the manifest's `.sql` files that a type claims.  From those it plans the run with the generator's own code, asks each query's database through a describer, and writes a sidecar beside each `.sql` file.

The models and the query methods are the parts of the generated code that a sidecar decides: a type's own file, its constants and token methods, is the same with a sidecar or without one.

## Shared code

Code that both the generator and the tool use lives in the generator assembly.  The tool references `src/SqlSource/SqlSource.csproj` by a plain `ProjectReference`, and the generator's project lists `SqlSource.Tool` under `InternalsVisibleTo`, so the tool calls the generator's internal types directly and copies none of them.

The tool plans a run with the generator's path resolver, readers of settings files, parser and hash, among them `PathResolver`, `ListedSettingsFile`, `SettingsFileSet`, `SqlFileReader`, `QuerySettings` and `SqlQueryHash`, so that it claims the same files and computes the same hashes as a build.  [`GeneratorParityTests`](../../tests/SqlSource.Tool.Tests/Planning/GeneratorParityTests.cs) holds the two to the same claims, to the same `SQLSRC209` and `SQLSRC210`, and to the same `SQLSRC015` to `SQLSRC020` of the settings files a case reaches.  The tool also reads, compares and writes sidecars with the generator assembly's `SidecarReader`, `SidecarComparer` and `SidecarWriter`, the generator reads them with the same `SidecarReader`, and the tool reports its errors with the descriptors of `ToolDiagnostics`.

## Glossary

Each page uses these terms in the sense given here.  The words a user meets are introduced in [How SqlSource works](../../site/start/how-it-works.md#words), and each is defined in its section of the manual's reference.

### Bundle

One query of a bug report as files, a zip or a folder: `bundle.json`, which says what made it and what describing the query gave, `query.sql`, the [capture](#capture) of describing it, and, when it was described, `expected.json`, a sidecar of its entry.  `diagnose` makes one of a user's query, `replay` runs the pipeline from one with no database, and a raw bundle is renamed so that it may be posted ([bundles and replay](bundles.md)).

### Capture

A `DescribeCapture`: every call a describer made to an engine that answered, with each request and answer, in the order it made them.  `CapturingExchange` records one, and `ReplayingExchange` answers from one without asking the engine.

### Claim

A type claims the `.sql` files that the `Source` of its `[SqlSourceGenerate]` resolves to, through `PathResolver`, or with no `Source` the one file named for the type.  A file that no type claims is never parsed by the generator or read by the tool.

### Describer

An `IQueryDescriber`: the code that asks the databases of one dialect what a query's parameters and columns are, through a session it opens with each database.  `DescriberRegistry` holds one for each dialect, and which the released tool registers is [the host](tool.md#the-host).

### Dialect

A `SqlDialect`: the rules by which the parser reads a `.sql` file, resolved for each file before the parse.  The tool also chooses a database's describer by its dialect.

### Gated query

A statement with rows in whose SQL the PostgreSQL describer's `OuterJoinGate.IsGated` finds a word that can make a `NOT NULL` column of a table come back `NULL`, such as `LEFT` or `ROLLUP`.  A statement without rows is never gated.  A gated query's columns of a table are nullable by a heuristic until the [plan walk](#plan-walk) proves otherwise.

### Hint name

The name of a generated file, which `HintName` builds from identifier values: `<namespace>.<type>.g.cs` for a type's file, from its namespace and names, and `<full name>-Model.g.cs` for a model's, from its namespace and name.  The compiler compares hint names ignoring case and throws on a clash, so a name that would clash gets a hash added.

### Manifest

What the compiler is given for one project, or for one target framework of a project that has several, which the target `SqlSourceWriteManifest` writes to a file for the tool: the project's `.sql` files, the settings files, the `Compile` files, the folders the build writes into and the NuGet package folders, and a few properties of the SDK.  It holds no setting.  The tool reads it with `ManifestReader` into a `ProjectManifest`.

### Origin

The column of a table or view that a column of a result comes from, which the table match reads: the PostgreSQL describer's `ColumnOrigin`, from the row description and the catalog, and the SQL Server describer's, from the source columns of `sys.dm_exec_describe_first_result_set` (`SqlServerColumns.OriginOf`).  An expression, a column of a set operation and a system column have none.

### Plan walk

The PostgreSQL describer's reading of a query's `EXPLAIN` plan, in `NullabilityWalk`, to prove a column not nullable where the catalog alone cannot.  Whatever the walk cannot read keeps the answer it had before the walk, and is never a wrong `false`.

### Run unit

The one solution or project that a `describe` run is on, a `RunUnit`.  `RunUnitFinder` finds it from the path on the command line, the way `dotnet build` finds what to build.

### Settings level

A `SettingsLevel`: what one source says about the settings, whether the markers of a query and its file, or a settings file.  `QuerySettings.Resolve` puts a query's levels together, the most specific first.

### Sidecar

The `<file>.sql.json` file that `sqlsource describe` writes beside a `.sql` file, with what the database said of each of its queries.  Its model is `Sidecar`, its shape and the meaning of each key are [`schemas/sidecar-v1.schema.json`](../../schemas/sidecar-v1.schema.json), and its rules are [the sidecar format](sidecar-format.md).

## Reading guide

- [The generator](generator.md): the incremental pipeline and its steps, how the settings are read and resolved in two stages, how a settings file is read, how a `.sql` file is parsed, how each claimed file's sidecar is read and checked, the C# types, the converters and the models of a query, what is written for a type and for a model, how diagnostics travel, and the sidecar model the assembly holds.
- [The MSBuild files and the manifest](msbuild-and-manifest.md): what the props and targets hand the compiler, how they find the settings files, how the online build runs the tool before the compiler, and the manifest, whose format is the contract between the package and the tool, with its known limits.
- [The sidecar format](sidecar-format.md): the rules of the sidecar that its schema cannot say: the text's layout and key order, what is written when, the rules by which a file is read, which change to the format keeps `formatVersion` and which raises it, what the generator and the tool do with each version, and what `describe --check` compares.
- [The tool](tool.md): how `sqlsource` reads a command line and ends a run, the steps of a `describe` run from the run unit to the sidecars, watch mode, what each folder does and uses of the generator, how a run reports and logs, and what changes in a run of the build.
- [Bundles and replay](bundles.md): the bundle's files and how they are read and written, how `replay` runs the pipeline from one with no database and what it prints, the bundle fixtures, how `diagnose` makes a bundle of a user's query, and how a raw bundle is renamed: the steps that are the same for every engine, the contract an engine's part of the renaming implements, and how PostgreSQL's part and SQL Server's answer it.
- [The PostgreSQL describer](postgres-describer.md): the contract every describer implements, the exchange its calls go through and how a capture is recorded and replayed, then how the PostgreSQL describer describes one query, builds its parameters and columns, matches a table and chooses each error, and why no query can make it run a statement.
- [PostgreSQL nullability](postgres-nullability.md): how the describer decides whether a column can be null, from the catalog, the outer-join gate and the generic plan, and how the plan walk reads a plan's joins, outputs, expressions and set operations.
- [The SQL Server describer](sqlserver-describer.md): how the SQL Server describer opens a session and types a query's parameters: the server's reading of a declared type, the copies of a reused parameter and the probe that decides which copies count, the check of its parameters against the lexer's; how it describes the columns of the first result set in browse mode 2, with their origins and the server's nullability, narrowed where the query's text proves a column cannot be `NULL` and widened for a column of a CLR type that a set operator may have converted, which browse mode 1 clears for a view's column that passes a stored one on, and matches a table; how it chooses each error, why no query can make it run a statement, which of SqlClient's events reach the log, and the realistic corpus that proves its nullability.
- [The MySQL and MariaDB describer](mysql-describer.md): how the one describer of MySQL and MariaDB opens a session through MySqlConnector, what differs between the two engines and how it recognises the server's, the connection and its reset; the one call it asks of a query, a server-side prepare, and the definitions it reads of the answer by reflection into MySqlConnector; how it types a query's parameters from their declarations or the votes of their uses, describes its columns with the server's nullability, and chooses each error; and what it sends to the server.
- [The sqlfluff templater](templater.md): the templating plan that the C# parser gives and the Python port reproduces, the module of the port that mirrors each C# file, the corpus that keeps the two equal and how it is written again, how a plan is rendered for sqlfluff with its stand-ins and dialect pairs, and the templater's known limitations.
