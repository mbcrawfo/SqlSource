using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using SqlSource.Diagnostics;
using SqlSource.Generation;
using SqlSource.Generation.Chains;
using SqlSource.Generation.Converters;
using SqlSource.Generation.Emitting;
using SqlSource.Generation.Exceptions;
using SqlSource.Generation.Methods;
using SqlSource.Generation.Models;
using SqlSource.Generation.Paths;
using SqlSource.Generation.Repositories;
using SqlSource.Generation.Sidecars;
using SqlSource.Generation.Types;
using SqlSource.Generation.Types.Drivers;
using SqlSource.Generation.Types.MappedTypes;
using SqlSource.Parsing;
using SqlSource.Settings;

namespace SqlSource;

/// <summary>
/// Generates C# source for SQL queries.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class SqlSourceGenerator : IIncrementalGenerator
{
    // The generated code targets .NET 8 and later.  This method first appeared there, and a generated method calls
    // it to check an argument, so its presence is the test.
    private const string FloorType = "System.ArgumentException";

    private const string FloorMember = "ThrowIfNullOrWhiteSpace";

    // Where the compiler puts the switch for the engines not yet released.
    private const string UnreleasedEnginesKey = "build_property." + UnreleasedEngines.PropertyName;

    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        RegisterAttribute(context);
        RegisterExceptions(context);
        var settingsFiles = ReadSettingsFiles(context);
        var claims = ClaimFiles(context);
        ReportSettingsFiles(context, settingsFiles, claims.SqlPaths);
        var fileLevels = ReadSettings(claims.SqlFiles, settingsFiles);
        var unreleased = ReadUnreleasedEngines(context);
        var parsedFiles = ParseFiles(context, claims.SqlFiles, settingsFiles, claims.ClaimedPaths, unreleased);
        var typeQueries = SelectTypeQueries(claims.ClaimingTypes, parsedFiles.Sorted, fileLevels);
        var globalMarks = ReportGlobalConnections(context, claims.ClaimingTypes);
        var repositories = ReadRepositories(context, typeQueries, globalMarks);
        var sidecars = CheckSidecars(
            context,
            claims.ClaimedPaths,
            unreleased,
            typeQueries,
            parsedFiles,
            claims.RepeatedPaths
        );
        var typing = TypeFiles(context, sidecars.Checks, parsedFiles.Sorted, fileLevels);
        var converters = FindConverters(context, typing.MappedTypeConverters, typing.TypingLibraryProbe);
        var models = CollectModels(context, typing.Files, typeQueries);
        ReportDrivers(context, typing, sidecars, parsedFiles);
        ReportProblems(context, sidecars, typing, models);
        RegisterModelSources(context, models.Models, parsedFiles.EachFile, claims.RepeatedPaths);
        RegisterTypeSources(context, typeQueries);
        RegisterMethodSources(context, settingsFiles, typeQueries, models, typing, converters, repositories);
    }

    // The attribute's file, which every compilation gets before the pipeline runs, with the generator's own file of
    // Microsoft.CodeAnalysis.EmbeddedAttribute, which marks its types, a library's class of conversions and the row
    // buffer as the project's own, unseen by a project that sees its internals.  AttributeSource.EmbeddedText says why
    // it is not AddEmbeddedAttributeDefinition.
    private static void RegisterAttribute(IncrementalGeneratorInitializationContext context) =>
        context.RegisterPostInitializationOutput(static output =>
        {
            output.AddSource(
                AttributeSource.EmbeddedHintName,
                SourceText.From(AttributeSource.EmbeddedText, Encoding.UTF8)
            );
            output.AddSource(AttributeSource.HintName, SourceText.From(AttributeSource.Text, Encoding.UTF8));
        });

    // The exceptions' file, which every compilation gets unless one referenced assembly that it sees gives it all three
    // exceptions.  The probe, like the framework check, runs on every compilation, three lookups and nothing for each
    // tree, and gives an equal value until a reference changes.
    private static void RegisterExceptions(IncrementalGeneratorInitializationContext context)
    {
        var probe = context
            .CompilationProvider.Select(ExceptionProbe.Read)
            .WithTrackingName(TrackingNames.ExceptionProbe);

        var isPublic = context
            .AnalyzerConfigOptionsProvider.Select(static (options, _) => PublicExceptions.Read(options.GlobalOptions))
            .WithTrackingName(TrackingNames.PublicExceptions);

        context.RegisterSourceOutput(probe.Combine(isPublic), AddExceptions);
    }

    // The project's settings files, each read once, with the chain of every folder.  Their problems are reported by
    // ReportSettingsFiles, for the files that a chain reaches.
    private static IncrementalValueProvider<SettingsFileSet> ReadSettingsFiles(
        IncrementalGeneratorInitializationContext context
    ) =>
        context
            .AdditionalTextsProvider.Where(static file => ListedSettingsFile.IsSettingsFile(file.Path))
            .Select(
                static (file, cancellationToken) =>
                    ListedSettingsFile.Read(file, SettingsFileSide.Build, cancellationToken)
            )
            .WhereNotNull()
            .WithTrackingName(TrackingNames.SettingsFile)
            .Collect()
            .Select(static (files, _) => SettingsFileSet.Of(files))
            .WithTrackingName(TrackingNames.SettingsFiles);

    // The files each type claims, from the declarations that carry the attribute and the list of paths alone.  Where
    // each query's members go is known only once its file is parsed, so a type carries every name it already has, and
    // an edit that adds a member to it runs its later steps again.
    private static ClaimedFiles ClaimFiles(IncrementalGeneratorInitializationContext context)
    {
        var targetTypes = context
            .SyntaxProvider.ForAttributeWithMetadataName(
                AttributeSource.AttributeMetadataName,
                static (node, _) => TargetTypeReader.IsCandidate(node),
                TargetTypeReader.Read
            )
            .WhereNotNull()
            .WithTrackingName(TrackingNames.TargetTypes);

        var sqlFiles = context.AdditionalTextsProvider.Where(static file => SqlPath.IsSqlFile(file.Path));

        // The paths alone, so that resolving a type's Source does not depend on the text of any file.
        var listedPaths = sqlFiles.Select(static (file, _) => SqlFilePath.Create(file.Path)).WhereNotNull().Collect();

        var sqlPaths = listedPaths
            .Select(static (paths, _) => SqlPath.ToSortedSet(paths.Select(static path => path.NormalizedPath)))
            .WithTrackingName(TrackingNames.SqlPaths);

        // Two files whose paths differ only by case.  Almost always none, so this value almost never changes.
        var caseCollisions = listedPaths
            .Combine(sqlPaths)
            .Select(static (input, _) => PathCollision.Find(input.Left, input.Right))
            .WithTrackingName(TrackingNames.CaseCollisions);

        // The paths that the project lists more than once, under one spelling or two.  Almost always none, so this
        // value almost never changes.
        var repeatedPaths = listedPaths
            .Combine(sqlPaths)
            .Select(static (input, _) => SqlPath.FindRepeated(input.Left, input.Right))
            .WithTrackingName(TrackingNames.RepeatedPaths);

        var isSupportedFramework = context
            .CompilationProvider.Select(
                static (compilation, _) =>
                    compilation.GetTypeByMetadataName(FloorType)?.GetMembers(FloorMember).IsEmpty == false
            )
            .WithTrackingName(TrackingNames.SupportedFramework);

        // The project's language version, which is the same value until the project's parse options change.
        var unsupportedLanguageVersion = context
            .ParseOptionsProvider.Select(static (options, _) => LanguageSupport.FindUnsupportedVersion(options))
            .WithTrackingName(TrackingNames.UnsupportedLanguageVersion);

        var typeFiles = targetTypes
            .Combine(sqlPaths)
            .Combine(isSupportedFramework.Combine(unsupportedLanguageVersion))
            .Select(
                static (input, _) =>
                    PathResolver.Resolve(input.Left.Left, input.Left.Right, input.Right.Left, input.Right.Right)
            )
            .WithTrackingName(TrackingNames.TypeFiles);

        var claimedPaths = typeFiles
            .SelectMany(static (type, _) => type.Files)
            .Collect()
            .Select(static (paths, _) => SqlPath.ToSortedSet(paths))
            .WithTrackingName(TrackingNames.ClaimedPaths);

        // Reported for a file that a type claims only, as every other problem of a file is.
        context.RegisterSourceOutput(
            caseCollisions.Combine(claimedPaths),
            static (output, input) =>
            {
                foreach (
                    var collision in input.Left.Where(collision =>
                        SqlPath.Contains(input.Right, collision.NormalizedPath)
                    )
                )
                {
                    output.ReportDiagnostic(collision.ToDiagnostic());
                }
            }
        );

        return new ClaimedFiles(sqlFiles, sqlPaths, typeFiles, claimedPaths, repeatedPaths);
    }

    // The problems of each settings file that the chain of the folder of some .sql file or C# file reaches, whether or
    // not a type claims that .sql file or that C# file declares one.  A file beyond the first root file of every such
    // chain is never reported.
    private static void ReportSettingsFiles(
        IncrementalGeneratorInitializationContext context,
        IncrementalValueProvider<SettingsFileSet> settingsFiles,
        IncrementalValueProvider<EquatableArray<string>> sqlPaths
    )
    {
        // The paths of the C# files, which are equal until one is added, removed or renamed.  Like the framework check,
        // it runs on every compilation, and a project without a settings file looks at no tree.
        var compilePaths = context
            .CompilationProvider.Combine(settingsFiles)
            .Select(static (input, _) => CompilePathsOf(input.Left, input.Right))
            .WithTrackingName(TrackingNames.CompilePaths);

        // The folders the build writes into and the NuGet package folders, whose files are the build's or a package's
        // and reach nothing.  They are equal until a property changes.
        var buildFolders = context
            .AnalyzerConfigOptionsProvider.Select(static (options, _) => BuildFolders.Read(options.GlobalOptions))
            .WithTrackingName(TrackingNames.BuildFolders);

        // Each rooted path of the compilation's trees that is under no folder of the build, normalised when it is read.
        // The compiler gives a Compile item its full path, and a generator's post-initialization file, the attribute's
        // among them, a path of the generator's assembly, type and hint name under its base folder for generated
        // files.  In a build that is the compiler's output folder, which is under the intermediate folder, as the SDK's
        // own Compile items in obj are, so neither reaches anything, wherever the project puts obj.  Where the
        // compiler sets no base folder, as the test driver does, the path is relative, and a path that is not rooted
        // reaches nothing.
        var reachedSettingsFiles = settingsFiles
            .Combine(sqlPaths)
            .Combine(compilePaths.Combine(buildFolders))
            .Select(
                static (input, _) =>
                    input.Left.Left.Reached(input.Left.Right.Concat(input.Right.Right.ReachingPaths(input.Right.Left)))
            )
            .WithTrackingName(TrackingNames.ReachedSettingsFiles);

        context.RegisterSourceOutput(
            settingsFiles.Combine(reachedSettingsFiles),
            static (output, input) =>
            {
                foreach (var file in input.Left.FilesIn(input.Right))
                {
                    ReportAll(output, file.Diagnostics);
                }
            }
        );
    }

    // Stage two of the settings: the level of each file that the chain of its folder gives one.  It never reaches the
    // parse of a file.  An edit to a settings file resolves every file's level again, and each file whose level it
    // leaves alone gives an equal value.
    private static IncrementalValueProvider<EquatableArray<FileLevel>> ReadSettings(
        IncrementalValuesProvider<AdditionalText> sqlFiles,
        IncrementalValueProvider<SettingsFileSet> settingsFiles
    ) =>
        sqlFiles
            .Combine(settingsFiles)
            .Select(static (input, _) => LevelOf(input.Left, input.Right))
            .WhereNotNull()
            .WithTrackingName(TrackingNames.FileLevel)
            .Collect()
            .Select(static (levels, _) => ToSorted(levels, static file => file.NormalizedPath))
            .WithTrackingName(TrackingNames.FileLevels);

    // The switch for the engines not yet released, the project's property, which the compiler puts where
    // build/SqlSource.props shows it, as a CompilerVisibleProperty.  Another property's change reads it again and gives
    // an equal value, so no file is parsed and no sidecar read again.
    private static IncrementalValueProvider<UnreleasedEngines> ReadUnreleasedEngines(
        IncrementalGeneratorInitializationContext context
    ) =>
        context
            .AnalyzerConfigOptionsProvider.Select(
                static (options, _) =>
                    UnreleasedEngines.Of(
                        options.GlobalOptions.TryGetValue(UnreleasedEnginesKey, out var value) ? value : null
                    )
            )
            .WithTrackingName(TrackingNames.UnreleasedEngines);

    // Each claimed file parsed, by itself and sorted by path, with its parse errors reported.
    private static ParsedFiles ParseFiles(
        IncrementalGeneratorInitializationContext context,
        IncrementalValuesProvider<AdditionalText> sqlFiles,
        IncrementalValueProvider<SettingsFileSet> settingsFiles,
        IncrementalValueProvider<EquatableArray<string>> claimedPaths,
        IncrementalValueProvider<UnreleasedEngines> unreleased
    )
    {
        // Stage one of the settings: each file with what its parse depends on, from the chain of its folder.  It is
        // resolved here, before the parse, so that a change to a settings file parses only the files whose input it
        // changes.
        var fileInputs = sqlFiles
            .Combine(settingsFiles)
            .Combine(unreleased)
            .Select(
                static (input, _) =>
                {
                    var (file, settings) = input.Left;
                    var path = SqlPath.Normalize(file.Path);
                    return FileParseInput.Resolve(
                        file,
                        path,
                        path is null ? SettingsChain.None : settings.ChainOf(path),
                        input.Right
                    );
                }
            )
            .WithTrackingName(TrackingNames.FileParseInput);

        // Whether a type claims each file.  The claim is a value of its own, so a change to the claimed paths reads
        // only a file whose answer changed, and not every file that is claimed.
        var fileClaims = fileInputs
            .Combine(claimedPaths)
            .Select(static (input, _) => FileClaim.Of(input.Left, input.Right))
            .WithTrackingName(TrackingNames.FileClaim);

        // A file that no type claims is never read.
        var parsedFile = fileClaims
            .Select(
                static (claim, cancellationToken) =>
                    claim.IsClaimed ? SqlFileReader.Read(claim.Input, cancellationToken) : null
            )
            .WhereNotNull()
            .WithTrackingName(TrackingNames.ParsedFile);

        var parsedFiles = parsedFile
            .Collect()
            .Select(static (files, _) => ToSorted(files, static file => file.NormalizedPath))
            .WithTrackingName(TrackingNames.ParsedFiles);

        // Reported from the collected files, so that a file the project lists twice is reported once.
        context.RegisterSourceOutput(
            parsedFiles,
            static (output, files) =>
            {
                foreach (var diagnostic in files.SelectMany(static file => file.Errors.Concat(file.Warnings)))
                {
                    output.ReportDiagnostic(diagnostic.ToDiagnostic());
                }
            }
        );

        return new ParsedFiles(parsedFile, parsedFiles);
    }

    // Each type with the parsed files it claims, their levels, and the name of its file.
    private static IncrementalValuesProvider<TypeQueries> SelectTypeQueries(
        IncrementalValuesProvider<TypeFiles> typeFiles,
        IncrementalValueProvider<EquatableArray<ParsedSqlFile>> parsedFiles,
        IncrementalValueProvider<EquatableArray<FileLevel>> fileLevels
    )
    {
        // Two types whose files would have names equal ignoring case.  Almost always none, so this value almost
        // never changes and costs the steps after it nothing.
        var ambiguousHintNames = typeFiles
            .Select(static (type, _) => HintName.Create(type.Type))
            .Collect()
            .Select(static (names, _) => HintName.FindAmbiguous(names))
            .WithTrackingName(TrackingNames.AmbiguousHintNames);

        return typeFiles
            .Combine(parsedFiles)
            .Combine(ambiguousHintNames.Combine(fileLevels))
            .Select(
                static (input, _) => SelectFiles(input.Left.Left, input.Left.Right, input.Right.Left, input.Right.Right)
            )
            .WithTrackingName(TrackingNames.TypeQueries);
    }

    // The project's marks of global connections, with the broken ones reported once, whatever the repositories.  The
    // transform reads the marked symbol alone, and runs again only for a changed file; the check, which asks what a
    // member gives and where it is, runs on every compilation, as RepositoryShapes does, and its value is equal until a
    // problem changes.  It passes over the statics of every type marked [SqlSourceGenerate] and of their base types,
    // which the repositories' own candidates read.
    private static IncrementalValueProvider<EquatableArray<GlobalMark>> ReportGlobalConnections(
        IncrementalGeneratorInitializationContext context,
        IncrementalValuesProvider<TypeFiles> claimingTypes
    )
    {
        // The same value until a type comes to carry the attribute or loses it.
        var repositories = claimingTypes
            .Select(static (type, _) => type.Type.MetadataName)
            .Collect()
            .Select(
                static (names, _) =>
                    new EquatableArray<string>(
                        names
                            .Distinct(StringComparer.Ordinal)
                            .OrderBy(static name => name, StringComparer.Ordinal)
                            .ToImmutableArray()
                    )
            );

        var marks = context
            .SyntaxProvider.ForAttributeWithMetadataName(
                AttributeSource.ConnectionAttributeMetadataName,
                static (node, _) => GlobalMarkReader.IsCandidate(node),
                GlobalMarkReader.Read
            )
            .WhereNotNull()
            .Collect()
            .Select(static (each, _) => GlobalMarkReader.Sort(each))
            .WithTrackingName(TrackingNames.GlobalConnectionMarks);

        var checks = marks
            .Combine(repositories)
            .Combine(context.CompilationProvider)
            .Select(
                static (input, cancellationToken) =>
                    GlobalConnections.Check(input.Left.Left, input.Left.Right, input.Right, cancellationToken)
            )
            .WithTrackingName(TrackingNames.GlobalConnectionChecks);
        context.RegisterSourceOutput(checks, ReportAll);

        return marks;
    }

    // The candidates for a repository's connection and the settings and name of its interface, of each type that has a
    // repository query.  The read runs on every compilation, as the lookups of the models' names do: a base type, or a
    // type with the interface's name, may be declared in a file that ForAttributeWithMetadataName does not read again.
    // Its value is equal until a candidate or an interface's settings change, and a type with no repository query
    // costs it nothing.
    private static IncrementalValueProvider<EquatableArray<RepositoryShape>> ReadRepositories(
        IncrementalGeneratorInitializationContext context,
        IncrementalValuesProvider<TypeQueries> typeQueries,
        IncrementalValueProvider<EquatableArray<GlobalMark>> globalMarks
    )
    {
        var interfacesOn = context
            .AnalyzerConfigOptionsProvider.Select(
                static (options, _) => RepositoryInterfaces.Read(options.GlobalOptions)
            )
            .WithTrackingName(TrackingNames.RepositoryInterfaces);

        // The types that have a repository query, which is the same value until one comes or goes, or the declaration
        // of one changes.  A type's node runs again only when its queries or their levels change.
        var repositoryTypes = typeQueries
            .Select(static (type, _) => RepositoryTypes.Of(type))
            .WhereNotNull()
            .Collect()
            .Select(static (types, _) => new EquatableArray<TargetType>(types))
            .WithTrackingName(TrackingNames.RepositoryTypes);

        var shapes = repositoryTypes
            .Combine(context.CompilationProvider)
            .Combine(interfacesOn.Combine(globalMarks))
            .Select(
                static (input, cancellationToken) =>
                    RepositoryShapeReader.Read(
                        input.Left.Left,
                        input.Left.Right,
                        input.Right.Left,
                        input.Right.Right,
                        cancellationToken
                    )
            )
            .WithTrackingName(TrackingNames.RepositoryShapes);

        return shapes;
    }

    // What every type needs of each file, and the check of each claimed file's sidecar against it.
    private static CheckedSidecars CheckSidecars(
        IncrementalGeneratorInitializationContext context,
        IncrementalValueProvider<EquatableArray<string>> claimedPaths,
        IncrementalValueProvider<UnreleasedEngines> unreleased,
        IncrementalValuesProvider<TypeQueries> typeQueries,
        ParsedFiles parsedFiles,
        IncrementalValueProvider<EquatableArray<string>> repeatedPaths
    )
    {
        // The sidecars are an input of their own, so that an edit to one reads nothing that a .sql file feeds.  A
        // sidecar whose .sql file no type claims is never read, and no step after the read holds its text.  The read
        // does not have the file's engine, so it takes the switch of the unreleased engines, which says how a MySQL or
        // MariaDB entry's types are read.
        var sidecars = context
            .AdditionalTextsProvider.Where(static file => SqlPath.IsSidecarFile(file.Path))
            .Combine(claimedPaths.Combine(unreleased))
            .Select(static (input, _) => SidecarInput.Create(input.Left, input.Right.Left, input.Right.Right))
            .WithTrackingName(TrackingNames.SidecarInput)
            .WhereNotNull()
            .Select(static (input, cancellationToken) => SidecarFileReader.Read(input, cancellationToken))
            .WithTrackingName(TrackingNames.SidecarFile)
            .Collect()
            .Select(static (files, _) => ToSortedSidecars(files))
            .WithTrackingName(TrackingNames.Sidecars);

        // What every type needs of each file, merged and sorted by path, so that a file finds its needs with a search.
        // A change to a type that leaves what it needs alone gives an equal value and checks nothing again.
        var fileNeeds = typeQueries
            .Select(static (type, _) => SidecarNeeds.OfType(type))
            .WithTrackingName(TrackingNames.TypeNeeds)
            .SelectMany(static (files, _) => files)
            .Collect()
            .Select(static (files, _) => SidecarNeeds.Merge(files))
            .WithTrackingName(TrackingNames.FileNeeds);

        // Each claimed file from its own ParsedFile node.  The compiler matches the nodes after a SelectMany by their
        // place, and these nodes follow the additional texts, so a file added, removed or renamed moves no other
        // file's check.  A path listed twice has a node for each listing, and the two would report its problems twice.
        // So it is checked from the collected files instead, whose nodes are matched by their place, a cost that a
        // project with no path listed twice never pays.
        var files = new FileNodes<ParsedSqlFile>(
            parsedFiles
                .EachFile.Combine(repeatedPaths)
                .Select(
                    static (input, _) => SqlPath.Contains(input.Right, input.Left.NormalizedPath) ? null : input.Left
                )
                .WhereNotNull(),
            parsedFiles
                .Sorted.Combine(repeatedPaths)
                .SelectMany(static (input, _) => FilesOfRepeatedPaths(input.Left, input.Right))
        );

        // One check for each claimed file, whatever the number of its types, so that each problem is reported once.
        // Each file gathers its own sidecar and needs, so an edit to one file or one sidecar checks that file alone.
        var sidecarChecks = files.Then(each =>
            each.Combine(fileNeeds.Combine(sidecars))
                .Select(static (input, _) => SidecarCheckInput.Gather(input.Left, input.Right.Left, input.Right.Right))
                .WithTrackingName(TrackingNames.SidecarCheckInput)
                .Select(static (input, _) => SidecarChecker.Check(input))
                .WithTrackingName(TrackingNames.SidecarCheck)
        );

        return new CheckedSidecars(fileNeeds, sidecarChecks);
    }

    // The C# types of each claimed file's usable entries, with the drivers and the mapped types they depend on.
    private static TypedFiles TypeFiles(
        IncrementalGeneratorInitializationContext context,
        FileNodes<SidecarCheckResult> sidecarChecks,
        IncrementalValueProvider<EquatableArray<ParsedSqlFile>> parsedFiles,
        IncrementalValueProvider<EquatableArray<FileLevel>> fileLevels
    )
    {
        // The Npgsql the project references, which chooses the column of the base map.  Like the framework check, it
        // runs on every compilation and gives an equal value until a reference changes.
        var npgsqlProbe = context
            .CompilationProvider.Select(static (compilation, _) => NpgsqlProbe.Read(compilation))
            .WithTrackingName(TrackingNames.NpgsqlProbe);

        // The Microsoft.Data.SqlClient the project references, the same way, which chooses the column of the SQL
        // Server map.
        var sqlClientProbe = context
            .CompilationProvider.Select(static (compilation, _) => SqlClientProbe.Read(compilation))
            .WithTrackingName(TrackingNames.SqlClientProbe);

        // The MySqlConnector the project references, the same way, which decides whether a query of MySQL or MariaDB
        // can have a method.
        var mySqlConnectorProbe = context
            .CompilationProvider.Select(static (compilation, _) => MySqlConnectorProbe.Read(compilation))
            .WithTrackingName(TrackingNames.MySqlConnectorProbe);

        // The three probes as one value, which typing and the methods read, equal until one of them changes.
        var drivers = npgsqlProbe
            .Combine(sqlClientProbe)
            .Combine(mySqlConnectorProbe)
            .Select(static (input, _) => new ReferencedDrivers(input.Left.Left, input.Left.Right, input.Right))
            .WithTrackingName(TrackingNames.ReferencedDrivers);

        // The libraries the project references, the same way, which the library switch needs to know which can be on.
        var libraryProbe = context
            .CompilationProvider.Select(static (compilation, _) => LibraryProbe.Read(compilation))
            .WithTrackingName(TrackingNames.LibraryProbe);

        // The probe without the libraries' versions, which typing does not read, so that a change of a version alone
        // types no file again.
        var typingLibraryProbe = libraryProbe.Select(
            static (probe, _) =>
                probe with
                {
                    NodaTimeVersion = null,
                    NetTopologySuiteVersion = null,
                    SqlServerBytesVersion = null,
                }
        );

        // The C# types that the type override names at any level, as a sorted list of their names, which an edit that
        // leaves the names alone gives again, equal.
        var mappedTypeNames = fileLevels
            .Combine(parsedFiles)
            .Select(static (input, _) => MappedTypeNames.Collect(input.Left, input.Right))
            .WithTrackingName(TrackingNames.MappedTypeNames);

        // The referenced assemblies that only a package the project does not list itself brings, as the build names
        // them, which mark a short name that finds a type of one.  Its value is equal until the build's list changes.
        var transitivePackageAssemblies = context
            .AnalyzerConfigOptionsProvider.Select(
                static (options, _) => TransitivePackageAssemblies.Read(options.GlobalOptions)
            )
            .WithTrackingName(TrackingNames.TransitivePackageAssemblies);

        // Those types resolved against the compilation, with the converters declared on those of a referenced
        // assembly.  Like the probe, it runs on every run, since the driver gives a new compilation each time: a few
        // lookups for each name, and none without an override.  A short name reads the index of each reference, which
        // is built once while the reference is the same.  Its value is equal until a type or a converter appears,
        // goes or changes, so nothing after it runs again.
        var resolvedTypes = context
            .CompilationProvider.Combine(mappedTypeNames)
            .Combine(transitivePackageAssemblies)
            .Select(
                static (input, cancellationToken) =>
                    MappedTypeResolver.Resolve(input.Left.Left, input.Left.Right, input.Right, cancellationToken)
            )
            .WithTrackingName(TrackingNames.ResolvedTypes);

        // The types alone, which the models read, so that a change to a library's converter types no file again.
        var mappedTypes = resolvedTypes
            .Select(static (resolved, _) => resolved.Types)
            .WithTrackingName(TrackingNames.MappedTypes);

        // The C# types of each claimed file's usable entries, a node for each file after its check, so that an edit to
        // one file or one sidecar types that file alone.  A file with no usable entry carries nothing to type.  Each
        // file keeps its input beside its types, so that the models read its entries without typing it again.  The
        // input keeps the type override, the column types and the library types of the file's level alone, so that a
        // change to another setting types no file again.
        var typedFiles = sidecarChecks.Then(each =>
            each.Combine(parsedFiles.Combine(fileLevels))
                .Combine(drivers.Combine(typingLibraryProbe.Combine(mappedTypes)))
                .Select(
                    static (input, _) =>
                        FileTypesInput.Gather(
                            input.Left.Left,
                            input.Left.Right.Left,
                            input.Left.Right.Right,
                            input.Right.Left,
                            input.Right.Right.Left,
                            input.Right.Right.Right
                        )
                )
                .WithTrackingName(TrackingNames.FileTypesInput)
                .Select(static (input, _) => new TypedFile(input, QueryTyper.Type(input)))
                .WithTrackingName(TrackingNames.TypedFile)
        );

        var fileTypes = typedFiles.Then(each =>
            each.Select(static (file, _) => file.Types).WithTrackingName(TrackingNames.FileTypes)
        );

        // The converters of the mapped types of referenced assemblies alone, so that a change to a type that leaves
        // them alone finds no converter again.
        var mappedTypeConverters = resolvedTypes
            .Select(static (resolved, _) => resolved.Converters)
            .WithTrackingName(TrackingNames.MappedTypeConverters);

        return new TypedFiles(
            npgsqlProbe,
            sqlClientProbe,
            drivers,
            libraryProbe,
            typingLibraryProbe,
            typedFiles,
            fileTypes,
            mappedTypeConverters
        );
    }

    // The project's converters, from the methods of its source that carry the converter attribute, from the mapped
    // types and from the libraries it references, with the problems of its methods reported, whatever the output.
    private static IncrementalValueProvider<ConverterSet> FindConverters(
        IncrementalGeneratorInitializationContext context,
        IncrementalValueProvider<EquatableArray<Converter>> mappedTypeConverters,
        IncrementalValueProvider<LibraryProbe> typingLibraryProbe
    )
    {
        // An edit to a method's declaration reads that method again, and goes no further unless the converter changes.
        var projectConverters = context
            .SyntaxProvider.ForAttributeWithMetadataName(
                AttributeSource.ConverterAttributeMetadataName,
                static (node, _) => ConverterReader.IsCandidate(node),
                ConverterReader.Read
            )
            .WithTrackingName(TrackingNames.ProjectConverters)
            .Collect()
            .Select(static (converters, _) => ConverterSet.Sort(converters));

        // The edges of the libraries the project references, from the probe without the libraries' versions, which they
        // do not read, so that a change of a version alone finds none again.
        var libraryConverters = typingLibraryProbe
            .Select(static (probe, _) => LibraryConverters.Of(probe))
            .WithTrackingName(TrackingNames.LibraryConverters);

        var converters = projectConverters
            .Combine(mappedTypeConverters)
            .Combine(libraryConverters)
            .Select(static (input, _) => ConverterSet.Of(input.Left.Left, input.Left.Right, input.Right))
            .WithTrackingName(TrackingNames.Converters);

        // The problems alone, so that an edit that changes none of them reports nothing again.
        context.RegisterSourceOutput(converters.Select(static (set, _) => set.Diagnostics), ReportAll);

        return converters;
    }

    // Each file's models, and the models every type's requests come to, checked against each other and the project.
    private static CollectedModels CollectModels(
        IncrementalGeneratorInitializationContext context,
        FileNodes<TypedFile> typedFiles,
        IncrementalValuesProvider<TypeQueries> typeQueries
    )
    {
        // The properties of each file's models and the errors of their names, once for each file, whatever the number
        // of types that claim it, since no setting of a type changes them.
        var fileModels = typedFiles.Then(each =>
            each.Select(static (file, _) => ModelReader.Read(file)).WithTrackingName(TrackingNames.FileModels)
        );

        // Every file's models, sorted by path, so that a type finds the models of each of its files with a search.
        var allFileModels = fileModels
            .EachFile.Collect()
            .Combine(fileModels.OfRepeatedPaths.Collect())
            .Select(static (input, _) => ToSorted(input.Left.AddRange(input.Right), static file => file.NormalizedPath))
            .WithTrackingName(TrackingNames.AllFileModels);

        // What each type asks for of its queries' models, which only its own settings decide.  A change to a type or
        // to a file's models that leaves the type's requests alone gives an equal value, and nothing after it runs.
        var typeModels = typeQueries
            .Combine(allFileModels)
            .Select(static (input, _) => TypeModels.Of(input.Left, input.Right))
            .WithTrackingName(TrackingNames.TypeModels);

        // The failure without its libraries of each query that a type claims at Models, which gets no models instead.
        // Apart from the requests, so that the requests stay equal when a failure's text changes.  Every type's
        // together, each once, as typing reported it: two types that claim one query at Models give the same failure.
        var libraryFailures = typeQueries
            .Combine(allFileModels)
            .Select(static (input, _) => TypeModels.LibraryFailuresOf(input.Left, input.Right))
            .WithTrackingName(TrackingNames.LibraryFailures)
            .Collect()
            .Select(static (failures, _) => MethodPlanner.Distinct(failures))
            .WithTrackingName(TrackingNames.AllLibraryFailures);

        // Every type's requests together, by full name, since two types or two queries can ask for one model.
        var modelGroups = typeModels
            .SelectMany(static (requests, _) => requests)
            .Collect()
            .Select(static (requests, _) => ModelCollector.Group(requests))
            .WithTrackingName(TrackingNames.ModelGroups);

        // The models' full names alone, which an edit that leaves every name alone gives again, equal.
        var modelNames = modelGroups
            .Select(static (groups, _) => ModelCollector.FullNamesOf(groups))
            .WithTrackingName(TrackingNames.ModelNames);

        // Those names that the project has already, as a type or a namespace.  Like the lookup of the mapped types, it
        // runs on every run, since the driver gives a new compilation each time: a few lookups for each name, and none
        // for a project without a model.  Its value is equal until a type or a namespace of a name appears or goes.
        var takenModelNames = context
            .CompilationProvider.Combine(modelNames)
            .Select(
                static (input, cancellationToken) =>
                    ModelNameChecker.FindTaken(input.Left, input.Right, cancellationToken)
            )
            .WithTrackingName(TrackingNames.TakenModelNames);

        // A step of its own, since it sees every request at once: it is where the requests of one full name are
        // checked against each other, and each model's name against the other models' and the project's, which
        // decides which models are generated and what is reported.
        var models = modelGroups
            .Combine(takenModelNames)
            .Select(static (input, _) => ModelCollector.Resolve(input.Left, input.Right))
            .WithTrackingName(TrackingNames.Models);

        return new CollectedModels(fileModels, allFileModels, libraryFailures, modelNames, models);
    }

    // Whether the Npgsql and the Microsoft.Data.SqlClient the project references are too old or newer than known, each
    // reported if a query needs an entry of the driver's own engine, and independently of the other.
    private static void ReportDrivers(
        IncrementalGeneratorInitializationContext context,
        TypedFiles typing,
        CheckedSidecars sidecars,
        ParsedFiles parsedFiles
    )
    {
        // Whether a query of the project needs an entry of an engine, whose types the driver decides.  Without one, the
        // driver is not reported on.
        var filesWithNeeds = sidecars.Needs.Combine(parsedFiles.Sorted);
        foreach (var engine in DatabaseEngines.All)
        {
            var usesEntries = filesWithNeeds
                .Select((input, _) => UsesEntriesOf(input.Left, input.Right, engine))
                .WithTrackingName(UsesEntriesName(engine));

            switch (engine)
            {
                case DatabaseEngine.PostgreSql:
                    RegisterDriverReport(context, typing.NpgsqlProbe, usesEntries);
                    break;
                case DatabaseEngine.SqlServer:
                    RegisterDriverReport(context, typing.SqlClientProbe, usesEntries);
                    break;
                case DatabaseEngine.MySql:
                case DatabaseEngine.MariaDb:
                    // MySqlConnector's probe reads no version, so it has nothing to report until unit 3-5.
                    break;
                default:
                    throw UnexpectedEnumValueException.Of(engine);
            }
        }
    }

    // The tracking name of the node that says whether a query of the project needs an entry of the engine.
    private static string UsesEntriesName(DatabaseEngine engine) =>
        engine switch
        {
            DatabaseEngine.PostgreSql => TrackingNames.UsesPostgresEntries,
            DatabaseEngine.SqlServer => TrackingNames.UsesSqlServerEntries,
            DatabaseEngine.MySql => TrackingNames.UsesMySqlEntries,
            DatabaseEngine.MariaDb => TrackingNames.UsesMariaDbEntries,
            _ => throw UnexpectedEnumValueException.Of(engine),
        };

    // Not located, and once for the project, however many of its queries need the driver.
    private static void RegisterDriverReport<TProbe>(
        IncrementalGeneratorInitializationContext context,
        IncrementalValueProvider<TProbe> probe,
        IncrementalValueProvider<bool> usesEntries
    )
        where TProbe : IDriverProbe =>
        context.RegisterSourceOutput(
            probe.Combine(usesEntries),
            static (output, input) => ReportDriver(output, input.Right, input.Left)
        );

    // The diagnostics of one driver, if a query needs an entry of its engine: whatever its probe finds.
    private static void ReportDriver(SourceProductionContext output, bool usesEntries, IDriverProbe probe)
    {
        if (!usesEntries)
        {
            return;
        }

        foreach (var finding in probe.Findings)
        {
            output.ReportDiagnostic(Diagnostic.Create(finding.Descriptor, Location.None, finding.Argument));
        }
    }

    // The problems of each file's sidecar, types and models, and of the models, each from a node of its own.
    private static void ReportProblems(
        IncrementalGeneratorInitializationContext context,
        CheckedSidecars sidecars,
        TypedFiles typing,
        CollectedModels models
    )
    {
        context.RegisterSourceOutput(sidecars.Checks.EachFile, ReportChecks);
        context.RegisterSourceOutput(sidecars.Checks.OfRepeatedPaths, ReportChecks);

        // Beside the checks' output, so that a change to the types alone reports the checks of no file again.
        context.RegisterSourceOutput(typing.FileTypes.EachFile, ReportTypes);
        context.RegisterSourceOutput(typing.FileTypes.OfRepeatedPaths, ReportTypes);

        // The failures of the types that the claims at Models defer, each once for the project.
        context.RegisterSourceOutput(models.LibraryFailures, ReportAll);

        // Beside the types' output, so that a change to the models alone reports the types of no file again.
        context.RegisterSourceOutput(models.FileModels.EachFile, ReportModels);
        context.RegisterSourceOutput(models.FileModels.OfRepeatedPaths, ReportModels);

        // Apart from the models' sources, so that a change to one model reports nothing again.
        context.RegisterSourceOutput(models.Models.Select(static (set, _) => set.Diagnostics), ReportAll);
    }

    // The file of each model, from the node of the file whose query gave it.
    private static void RegisterModelSources(
        IncrementalGeneratorInitializationContext context,
        IncrementalValueProvider<ModelSet> models,
        IncrementalValuesProvider<ParsedSqlFile> parsedFile,
        IncrementalValueProvider<EquatableArray<string>> repeatedPaths
    )
    {
        var modelsByFile = models
            .Combine(repeatedPaths)
            .Select(static (input, _) => ModelsByFile.Arrange(input.Left, input.Right))
            .WithTrackingName(TrackingNames.ModelsByFile);

        // The compiler matches the nodes after a SelectMany by their place, so each model is emitted from a node that
        // does not move when a model of another file or slot is added or removed.  A file's node stays with its
        // additional text: the compiler appends a text added, drops one removed and keeps the place of one replaced.
        // Inside it, a slot stays with its query and role.  So an edit writes the models whose record changed, and a
        // model added or removed writes itself and the models after it in its slot, those of the types sorted after
        // its own.
        var fileModelOutputs = parsedFile
            .Select(static (file, _) => file.NormalizedPath)
            .Combine(modelsByFile)
            .Select(static (input, _) => ModelsByFile.SlotsOf(input.Left, input.Right))
            .WithTrackingName(TrackingNames.FileModelSlots)
            .SelectMany(static (slots, _) => slots)
            .SelectMany(static (slot, _) => slot)
            .Select(static (model, _) => (model.HintName, Source: ModelEmitter.Emit(model)))
            .WithTrackingName(TrackingNames.ModelOutput);

        // A path the project lists twice has a node for each listing, and the two would add one file twice, which
        // throws and costs every type its code.  Its models are emitted from the arrangement instead, whose nodes are
        // matched by their place in its list, a cost that a project with no path listed twice never pays.
        var repeatedPathOutputs = modelsByFile
            .SelectMany(static (byFile, _) => byFile.OfRepeatedPaths)
            .Select(static (model, _) => (model.HintName, Source: ModelEmitter.Emit(model)))
            .WithTrackingName(TrackingNames.ModelOutput);

        context.RegisterSourceOutput(fileModelOutputs, AddModel);
        context.RegisterSourceOutput(repeatedPathOutputs, AddModel);
    }

    // The file of each type, and its diagnostics.
    private static void RegisterTypeSources(
        IncrementalGeneratorInitializationContext context,
        IncrementalValuesProvider<TypeQueries> typeQueries
    )
    {
        var typeOutputs = typeQueries
            .Select(static (type, _) => TypeEmitter.Emit(type))
            .WithTrackingName(TrackingNames.TypeOutput);

        context.RegisterSourceOutput(
            typeOutputs,
            static (output, type) =>
            {
                ReportAll(output, type.Diagnostics);

                if (type.Source is not null)
                {
                    output.AddSource(type.HintName, SourceText.From(type.Source, Encoding.UTF8));
                }
            }
        );
    }

    // The file of each type's methods, and their diagnostics, with the clashes across types, SQLSRC281 at each member
    // of a settings file that turns on a library the project cannot use, and what is written once for the project.
    private static void RegisterMethodSources(
        IncrementalGeneratorInitializationContext context,
        IncrementalValueProvider<SettingsFileSet> settingsFiles,
        IncrementalValuesProvider<TypeQueries> typeQueries,
        CollectedModels models,
        TypedFiles typing,
        IncrementalValueProvider<ConverterSet> converters,
        IncrementalValueProvider<EquatableArray<RepositoryShape>> repositories
    )
    {
        // Whether each engine's driver allows its methods, and whether SQL Server's spatial read path can be taken,
        // from the probe of the libraries without their versions: the same value until a reference changes.
        var drivers = typing
            .Drivers.Combine(typing.TypingLibraryProbe)
            .Select(static (input, _) => MethodDrivers.Of(input.Left, input.Right))
            .WithTrackingName(TrackingNames.MethodDrivers);

        var assignments = models.Models.Select(static (set, _) => set.Assignments);

        // The libraries that the project references older than their floor, without their versions, which are the same
        // value while a version stays on one side of its floor.
        var librariesBelowTheFloor = typing
            .LibraryProbe.Select(static (probe, _) => MethodsInput.BelowTheFloorOf(probe))
            .WithTrackingName(TrackingNames.LibrariesBelowTheFloor);

        // Each type's own slice of what its methods need, which is equal until something of the type changes: its
        // queries and its names, its files' models, the models its queries got, the drivers, the converters of the
        // types that its type overrides, column types and markers chose, the libraries below their floor, or its
        // repository's shape.
        var typeMethods = typeQueries
            .Combine(models.AllFileModels.Combine(assignments))
            .Combine(drivers.Combine(converters.Combine(librariesBelowTheFloor)))
            .Combine(repositories)
            .Select(
                static (input, _) =>
                    MethodsInput.Gather(
                        input.Left.Left.Left,
                        input.Left.Left.Right.Left,
                        input.Left.Left.Right.Right,
                        input.Left.Right.Left,
                        input.Left.Right.Right.Left,
                        input.Left.Right.Right.Right,
                        input.Right
                    )
            )
            .WithTrackingName(TrackingNames.MethodsInput)
            .Select(static (input, _) => MethodPlanner.Plan(input))
            .WithTrackingName(TrackingNames.TypeMethods);

        // Every type's methods as a call sees them, with the place of each query's name: an edit to a query's SQL that
        // moves no query's name leaves them equal, and one that moves a later query's name runs the steps after them
        // again, whose values stay equal when nothing clashes.
        var signatures = typeMethods
            .Select(static (methods, _) => MethodSignature.Of(methods))
            .Collect()
            .Select(static (each, _) => ToSortedSignatures(each))
            .WithTrackingName(TrackingNames.MethodSignatures);

        // The extension classes' full names, which almost never change.
        var extensionClassNames = signatures
            .Select(static (each, _) => ExtensionClassNamesOf(each))
            .WithTrackingName(TrackingNames.ExtensionClassNames);

        // Every type's repository interface, where it goes, which almost never changes.
        var interfaces = typeMethods
            .Select(static (methods, _) => InterfaceSignature.Of(methods))
            .WhereNotNull()
            .Collect()
            .Select(static (each, _) => ToSortedInterfaces(each))
            .WithTrackingName(TrackingNames.InterfaceSignatures);

        // Those names that the project has already, as a type or a namespace.  Like the lookup of the models' names, it
        // runs on every run, since the driver gives a new compilation each time, and its value is equal until a type or
        // a namespace of a name appears or goes.
        var takenExtensionClasses = context
            .CompilationProvider.Combine(extensionClassNames)
            .Select(
                static (input, cancellationToken) =>
                    ModelNameChecker.FindTaken(input.Left, input.Right, cancellationToken)
            )
            .WithTrackingName(TrackingNames.TakenExtensionClasses);

        // A step of its own, since it sees every type's methods at once: where the methods of two types are compared,
        // each extension class's name with the project's and the models', and each interface's name with the models',
        // the extension classes' and the other interfaces'.
        var conflicts = signatures
            .Combine(interfaces)
            .Combine(takenExtensionClasses)
            .Combine(models.ModelNames)
            .Select(
                static (input, _) =>
                    MethodConflicts.Find(input.Left.Left.Left, input.Left.Left.Right, input.Left.Right, input.Right)
            )
            .WithTrackingName(TrackingNames.MethodConflicts);

        // Each type's file, from its own slice of the conflicts, so that a clash re-emits only the types it touches.
        var methodOutputs = typeMethods
            .Combine(conflicts)
            .Select(
                static (input, _) =>
                    (
                        Methods: input.Left,
                        Dropped: input.Right.DroppedOf(input.Left.TypeKey),
                        Blocked: input.Right.IsBlocked(input.Left.TypeKey),
                        InterfaceBlocked: input.Right.IsInterfaceBlocked(input.Left.TypeKey)
                    )
            )
            .Select(
                static (input, _) =>
                    MethodEmitter.Emit(input.Methods, input.Dropped, input.Blocked, input.InterfaceBlocked)
            )
            .WithTrackingName(TrackingNames.MethodOutput);

        // The problems of every type's methods together, each once: a file that two types claim gives both the same
        // problems of its queries.
        var methodDiagnostics = typeMethods
            .Select(static (methods, _) => methods.Diagnostics)
            .Collect()
            .Select(static (diagnostics, _) => MethodPlanner.Distinct(diagnostics))
            .WithTrackingName(TrackingNames.MethodDiagnostics);

        // The libraries that a settings file turns on and the project cannot use, each once, without the positions of
        // their members, which no step before this one carries: an edit of a settings file that only moves a member
        // types and plans nothing again, and finds the member again here, in the file as it is read now.
        var settingsFileLibraryUses = typeMethods
            .Select(static (methods, _) => methods.SettingsFileLibraries)
            .Collect()
            .Select(static (uses, _) => SettingsFileLibraryUse.Distinct(uses))
            .WithTrackingName(TrackingNames.SettingsFileLibraryUses);

        var settingsFileLibraryDiagnostics = settingsFileLibraryUses
            .Combine(settingsFiles)
            .Select(static (input, _) => SettingsFileLibraryUse.Locate(input.Left, input.Right))
            .WithTrackingName(TrackingNames.SettingsFileLibraryDiagnostics);

        context.RegisterSourceOutput(methodDiagnostics, ReportAll);
        context.RegisterSourceOutput(settingsFileLibraryDiagnostics, ReportAll);
        context.RegisterSourceOutput(conflicts, ReportConflicts);
        context.RegisterSourceOutput(
            methodOutputs.Select(static (output, _) => (output.HintName, output.Source)),
            AddFile
        );

        RegisterProjectOutputs(context, typeMethods, methodOutputs, typing);
    }

    // What is written once for the project from every type's methods: the row buffer's file, SQLSRC273 for each engine
    // whose methods have no driver, the class of each library whose conversion a method calls, and SQLSRC282 for each
    // package older than its floor that a query's library needs.
    private static void RegisterProjectOutputs(
        IncrementalGeneratorInitializationContext context,
        IncrementalValuesProvider<TypeMethods> typeMethods,
        IncrementalValuesProvider<(string HintName, string? Source, bool UsesRowBuffer)> methodOutputs,
        TypedFiles typing
    )
    {
        // Whether a method the project keeps reads its rows into the buffer, which almost never changes: the buffer's
        // file is written once for the project, however many methods use it.
        var usesRowBuffer = methodOutputs
            .Select(static (output, _) => output.UsesRowBuffer)
            .Collect()
            .Select(static (each, _) => each.Contains(true))
            .WithTrackingName(TrackingNames.UsesRowBuffer);

        context.RegisterSourceOutput(usesRowBuffer, AddRowBuffer);

        // The engines of the project's queries with a method, which almost never change.
        var methodEngines = typeMethods
            .Select(static (methods, _) => methods.MethodEngines)
            .Collect()
            .Select(static (engines, _) => engines.Aggregate(MethodEngines.None, static (all, engine) => all | engine))
            .WithTrackingName(TrackingNames.MethodEngines);

        // Not located, and once for the project and engine, however many of its queries need the driver.
        context.RegisterSourceOutput(methodEngines.Combine(typing.Drivers), ReportMissingDrivers);

        // The libraries whose generated conversion a method calls, each once, which almost never change.
        var conversionLibraries = typeMethods
            .Select(static (methods, _) => methods.ConversionLibraries)
            .Collect()
            .Select(static (each, _) => DistinctLibraries(each))
            .WithTrackingName(TrackingNames.ConversionLibraries);

        // The class of each of those libraries, in a file of its own, once for the project however many methods call
        // it.
        var libraryConversionOutputs = conversionLibraries
            .SelectMany(static (libraries, _) => libraries)
            .Select(
                static (used, _) =>
                    (
                        HintName: LibraryConverters.HintNameOf(used.Library),
                        Source: LibraryConverters.SourceOf(used.Library)
                    )
            )
            .WithTrackingName(TrackingNames.LibraryConversionOutput);

        context.RegisterSourceOutput(libraryConversionOutputs, AddFile);

        // The libraries that the queries with a method use, each once for each engine, which almost never change.
        var usedLibraries = typeMethods
            .Select(static (methods, _) => methods.UsedLibraries)
            .Collect()
            .Select(static (each, _) => DistinctUses(each))
            .WithTrackingName(TrackingNames.UsedLibraries);

        // Not located, and once for the project and package, however many of its queries, of either engine, use it.
        context.RegisterSourceOutput(usedLibraries.Combine(typing.LibraryProbe), ReportLibrariesBelowTheFloor);
    }

    private static void ReportChecks(SourceProductionContext output, SidecarCheckResult check) =>
        ReportAll(output, check.Diagnostics);

    private static void ReportTypes(SourceProductionContext output, FileTypes types) =>
        ReportAll(output, types.Diagnostics);

    private static void ReportModels(SourceProductionContext output, FileModels models) =>
        ReportAll(output, models.Diagnostics);

    private static void AddModel(SourceProductionContext output, (string HintName, string Source) model) =>
        output.AddSource(model.HintName, SourceText.From(model.Source, Encoding.UTF8));

    private static void ReportConflicts(SourceProductionContext output, MethodConflicts conflicts) =>
        ReportAll(output, conflicts.Diagnostics);

    // A file of a type's methods or of a library's conversions, when it has a source.
    private static void AddFile(SourceProductionContext output, (string HintName, string? Source) file)
    {
        if (file.Source is not null)
        {
            output.AddSource(file.HintName, SourceText.From(file.Source, Encoding.UTF8));
        }
    }

    // The project's one row buffer, when a method it keeps uses it.
    private static void AddRowBuffer(SourceProductionContext output, bool usesRowBuffer)
    {
        if (usesRowBuffer)
        {
            output.AddSource(RowBuffer.HintName, SourceText.From(RowBuffer.Source, Encoding.UTF8));
        }
    }

    // The libraries of every type's conversions, each once, in the order of SqlLibrary, so that the value does not
    // depend on the order of the compilation's types.
    private static EquatableArray<LibraryValue> DistinctLibraries(ImmutableArray<EquatableArray<LibraryValue>> each) =>
        new(
            each.SelectMany(static libraries => libraries)
                .Distinct()
                .OrderBy(static library => library.Library)
                .ToImmutableArray()
        );

    // The libraries that every type's queries use, each once for each engine, in the order of LibraryUse, so that the
    // value does not depend on the order of the compilation's types.
    private static EquatableArray<LibraryUse> DistinctUses(ImmutableArray<EquatableArray<LibraryUse>> each) =>
        new(
            each.SelectMany(static uses => uses)
                .Distinct()
                .OrderBy(static use => use, LibraryUse.Order)
                .ToImmutableArray()
        );

    // SQLSRC282 for each package that the libraries a query with a method uses need on its engine and that the project
    // references older than its floor, each once: NetTopologySuite, used on both engines, is one error.
    private static void ReportLibrariesBelowTheFloor(
        SourceProductionContext output,
        (EquatableArray<LibraryUse> Uses, LibraryProbe Probe) input
    )
    {
        var probe = input.Probe;
        var packages = input.Uses.SelectMany(use => probe.PackagesBelowTheFloor(use.Library, use.Engine)).Distinct();
        foreach (var (name, version, floor) in packages)
        {
            output.ReportDiagnostic(
                Diagnostic.Create(SqlDiagnostics.LibraryBelowTheFloor, Location.None, name, version, floor)
            );
        }
    }

    // The exceptions' file, internal or public, unless a referenced assembly gives the project all three, and
    // SQLSRC022, SQLSRC023 or SQLSRC038, not located and once for the project, when the copies it sees are not one
    // usable set.  Under SQLSRC038 the project uses the referenced copy, which its methods bind to, and writes none.
    private static void AddExceptions(SourceProductionContext output, (ExceptionProbe Probe, bool IsPublic) input)
    {
        var probe = input.Probe;
        switch (probe.Origin)
        {
            case ExceptionOrigin.Own:
                break;
            case ExceptionOrigin.Referenced:
                return;
            case ExceptionOrigin.BeforeNet6:
                Report(SqlDiagnostics.ExceptionsBeforeNet6);
                return;
            case ExceptionOrigin.SeenTwice:
                Report(SqlDiagnostics.ExceptionsSeenTwice);
                break;
            case ExceptionOrigin.OtherShape:
                Report(SqlDiagnostics.ExceptionsOfAnotherShape);
                break;
            default:
                throw UnexpectedEnumValueException.Of(probe.Origin);
        }

        output.AddSource(
            ExceptionSource.HintName,
            SourceText.From(ExceptionSource.TextFor(input.IsPublic), Encoding.UTF8)
        );

        void Report(DiagnosticDescriptor descriptor) =>
            output.ReportDiagnostic(Diagnostic.Create(descriptor, Location.None, string.Join(", ", probe.Assemblies)));
    }

    // SQLSRC273 for each engine that a query with a method has and whose driver the project does not reference.
    private static void ReportMissingDrivers(
        SourceProductionContext output,
        (MethodEngines Engines, ReferencedDrivers Drivers) input
    )
    {
        foreach (var engine in DatabaseEngines.All)
        {
            if ((input.Engines & engine.ToMethodEngines()) != 0 && !input.Drivers.Of(engine).Referenced)
            {
                output.ReportDiagnostic(
                    Diagnostic.Create(
                        SqlDiagnostics.DriverNotReferenced,
                        Location.None,
                        engine.DatabaseName(),
                        engine.DriverName()
                    )
                );
            }
        }
    }

    private static void ReportAll(SourceProductionContext output, EquatableArray<DiagnosticInfo> diagnostics)
    {
        foreach (var diagnostic in diagnostics)
        {
            output.ReportDiagnostic(diagnostic.ToDiagnostic());
        }
    }

    // One element for each path, the first the project lists, in the order of SqlPath.Comparer.
    private static EquatableArray<T> ToSorted<T>(ImmutableArray<T> items, Func<T, string> pathOf)
        where T : IEquatable<T> =>
        new(
            items
                .GroupBy(pathOf, SqlPath.Comparer)
                .Select(static group => group.First())
                .OrderBy(pathOf, SqlPath.Comparer)
                .ToImmutableArray()
        );

    // Every type's signatures, by the type's key and then by name, so that the value does not depend on the order of
    // the compilation's types.
    private static EquatableArray<MethodSignature> ToSortedSignatures(
        ImmutableArray<EquatableArray<MethodSignature>> each
    ) =>
        new(
            each.SelectMany(static signatures => signatures)
                .OrderBy(static signature => signature.TypeKey, StringComparer.Ordinal)
                .ThenBy(static signature => signature.Name, StringComparer.Ordinal)
                .ToImmutableArray()
        );

    // The interfaces of the types that get one, sorted ordinally by the type's key.
    private static EquatableArray<InterfaceSignature> ToSortedInterfaces(ImmutableArray<InterfaceSignature> each) =>
        new(each.OrderBy(static signature => signature.TypeKey, StringComparer.Ordinal).ToImmutableArray());

    // The distinct full names of the extension classes, in ordinal order.
    private static EquatableArray<string> ExtensionClassNamesOf(EquatableArray<MethodSignature> signatures) =>
        new(
            signatures
                .Select(static signature => signature.ExtensionClassFullName)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(static name => name, StringComparer.Ordinal)
                .ToImmutableArray()
        );

    // One sidecar for each .sql file, in the order of SqlPath.Comparer.  Of two whose paths differ only by case, the
    // one spelled as its .sql file's path with .json after it is kept, since that is the file the tool reads and
    // writes, and the first the project lists when neither is.  A path almost always has one sidecar, which is kept
    // without a look at its spelling.
    private static EquatableArray<SidecarFile> ToSortedSidecars(ImmutableArray<SidecarFile> files) =>
        new(
            files
                .GroupBy(static file => file.SqlPath, SqlPath.Comparer)
                .Select(static group =>
                    group.Skip(1).Any()
                        ? group.FirstOrDefault(static file => file.IsSpelledAsItsSqlFile) ?? group.First()
                        : group.First()
                )
                .OrderBy(static file => file.SqlPath, SqlPath.Comparer)
                .ToImmutableArray()
        );

    // Whether a file with needs is described by this engine.  A search for each file with needs, so that the cost does
    // not grow with the files that have none.
    private static bool UsesEntriesOf(
        EquatableArray<FileNeeds> fileNeeds,
        EquatableArray<ParsedSqlFile> files,
        DatabaseEngine engine
    )
    {
        foreach (var needs in fileNeeds)
        {
            var index = SqlPath.IndexOf(files, needs.NormalizedPath, static file => file.NormalizedPath);
            if (index >= 0 && files[index].Engine == engine)
            {
                return true;
            }
        }

        return false;
    }

    // For each path the project lists more than once, the file of it, if a type claims it.  A search for each path, so
    // that the cost does not grow with the files.
    private static IEnumerable<ParsedSqlFile> FilesOfRepeatedPaths(
        EquatableArray<ParsedSqlFile> files,
        EquatableArray<string> repeatedPaths
    )
    {
        foreach (var path in repeatedPaths)
        {
            var index = SqlPath.IndexOf(files, path, static file => file.NormalizedPath);
            if (index >= 0)
            {
                yield return files[index];
            }
        }
    }

    // The path of each of the compilation's trees, and none when the project has no settings file.
    private static EquatableArray<string> CompilePathsOf(Compilation compilation, SettingsFileSet settingsFiles) =>
        settingsFiles.Files.Count == 0
            ? EquatableArray<string>.Empty
            : new EquatableArray<string>(
                compilation.SyntaxTrees.Select(static tree => tree.FilePath).ToImmutableArray()
            );

    // The file's level under the chain of its folder.  A project without a settings file gives no file a level, and
    // normalises no path here.
    private static FileLevel? LevelOf(AdditionalText file, SettingsFileSet settingsFiles) =>
        settingsFiles.Files.Count > 0 && SqlPath.Normalize(file.Path) is { } path
            ? FileLevel.Resolve(path, settingsFiles.ChainOf(path))
            : null;

    private static TypeQueries SelectFiles(
        TypeFiles type,
        EquatableArray<ParsedSqlFile> parsedFiles,
        EquatableArray<string> ambiguousHintNames,
        EquatableArray<FileLevel> fileLevels
    )
    {
        var files = ImmutableArray.CreateBuilder<ParsedSqlFile>(type.Files.Count);
        var settings = ImmutableArray.CreateBuilder<SettingsLevel>(type.Files.Count);

        // A search for each of the type's files, so that the cost does not grow with the files of other types.
        foreach (var path in type.Files)
        {
            var index = SqlPath.IndexOf(parsedFiles, path, static file => file.NormalizedPath);
            if (index < 0)
            {
                continue;
            }

            files.Add(parsedFiles[index]);
            var levelIndex = SqlPath.IndexOf(fileLevels, path, static file => file.NormalizedPath);
            settings.Add(levelIndex < 0 ? SettingsLevel.None : fileLevels[levelIndex].Level);
        }

        return new TypeQueries(
            type,
            new EquatableArray<ParsedSqlFile>(files.ToImmutable()),
            new EquatableArray<SettingsLevel>(settings.ToImmutable()),
            HintName.MakeUnique(HintName.Create(type.Type), ambiguousHintNames)
        );
    }

    // The project's .sql files and their paths, each type with the files it claims, every claimed path, and the paths
    // the project lists more than once.
    private readonly record struct ClaimedFiles(
        IncrementalValuesProvider<AdditionalText> SqlFiles,
        IncrementalValueProvider<EquatableArray<string>> SqlPaths,
        IncrementalValuesProvider<TypeFiles> ClaimingTypes,
        IncrementalValueProvider<EquatableArray<string>> ClaimedPaths,
        IncrementalValueProvider<EquatableArray<string>> RepeatedPaths
    );

    // Each claimed file parsed, a node for each item of the project's list, and the files collected, one for each path
    // and sorted by it.
    private readonly record struct ParsedFiles(
        IncrementalValuesProvider<ParsedSqlFile> EachFile,
        IncrementalValueProvider<EquatableArray<ParsedSqlFile>> Sorted
    );

    // What every type needs of each file, and the check of each claimed file's sidecar.
    private readonly record struct CheckedSidecars(
        IncrementalValueProvider<EquatableArray<FileNeeds>> Needs,
        FileNodes<SidecarCheckResult> Checks
    );

    // The drivers and the libraries the project references, each claimed file typed, its types alone, and the
    // converters of the mapped types.  Npgsql's and SqlClient's probes keep their own nodes beside the drivers', so
    // that each driver's report reads its probe alone and is not run again when another driver changes.
    private readonly record struct TypedFiles(
        IncrementalValueProvider<NpgsqlProbe> NpgsqlProbe,
        IncrementalValueProvider<SqlClientProbe> SqlClientProbe,
        IncrementalValueProvider<ReferencedDrivers> Drivers,
        IncrementalValueProvider<LibraryProbe> LibraryProbe,
        IncrementalValueProvider<LibraryProbe> TypingLibraryProbe,
        FileNodes<TypedFile> Files,
        FileNodes<FileTypes> FileTypes,
        IncrementalValueProvider<EquatableArray<Converter>> MappedTypeConverters
    );

    // Each file's models, every file's together, the failures without their libraries of each type's queries at Models,
    // the models' full names, and the models to emit with the problems of the requests.
    private readonly record struct CollectedModels(
        FileNodes<FileModels> FileModels,
        IncrementalValueProvider<EquatableArray<FileModels>> AllFileModels,
        IncrementalValueProvider<EquatableArray<DiagnosticInfo>> LibraryFailures,
        IncrementalValueProvider<EquatableArray<string>> ModelNames,
        IncrementalValueProvider<ModelSet> Models
    );

    // A step for each claimed file, in two chains: from each file's own ParsedFile node, for a path the project lists
    // once, and from the collected files, for a path it lists more than once.  A step is added to both by Then, under
    // its one tracking name.
    private readonly record struct FileNodes<T>(
        IncrementalValuesProvider<T> EachFile,
        IncrementalValuesProvider<T> OfRepeatedPaths
    )
    {
        public FileNodes<TResult> Then<TResult>(
            Func<IncrementalValuesProvider<T>, IncrementalValuesProvider<TResult>> step
        ) => new(step(EachFile), step(OfRepeatedPaths));
    }
}
