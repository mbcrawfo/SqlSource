using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using SqlSource.Generation.Exceptions;
using SqlSource.Snapshot;

namespace SqlSource.Testing.Generator.Corpus;

// The cases of the golden corpus of query methods: for each engine of CorpusEngine.All, the shared scenarios and then
// the engine's own, each named `<engine>/<scenario>`, the path of its golden file under GoldenFiles.Folder.  See "The
// golden corpus of query methods" in tests/README.md.  The shared scenarios are here and, by theme, in the other parts
// of this class: CorpusTokenScenarios.cs, CorpusTypeScenarios.cs, CorpusConverterScenarios.cs, CorpusListScenarios.cs,
// CorpusLibraryScenarios.cs and CorpusRepositoryScenarios.cs.  The scenarios only one engine has, which
// CorpusEngine.cs lists, are in CorpusLibraryScenarios.cs and CorpusEngineScenarios.cs.  The two cases outside the
// engines' rows, UnreleasedOff, are in CorpusUnreleasedScenarios.cs.
//
// Like the other files of this folder, it stays within Roslyn 4.14.0, since tests/SqlSource.Tests.RoslynFloor
// references this library.
internal static partial class QueryMethodCorpus
{
    // The settings of collections-no-pool, over the project's settings file: no row buffer.
    private const string ArrayPoolOff = /*lang=json,strict*/
        """{"generatorParameters": ["array-pool=off"]}""";

    // The settings of the -sync and -both scenarios, over the project's settings file: which methods a query gets.
    private const string MethodTypeSync = /*lang=json,strict*/
        """{"generatorParameters": ["method-type=sync"]}""";

    private const string MethodTypeBoth = /*lang=json,strict*/
        """{"generatorParameters": ["method-type=both"]}""";

    // The settings of the -caller-opens scenarios, over the project's settings file: a method opens no connection that
    // the user's code gives it.
    private const string OpenConnectionOff = /*lang=json,strict*/
        """{"generatorParameters": ["open-connection=off"]}""";

    private const string OpenConnectionOffMethodTypeBoth = /*lang=json,strict*/
        """{"generatorParameters": ["open-connection=off", "method-type=both"]}""";

    // The scenarios that every engine runs.  Cases reads it, so both stay in this part, where their order is kept.
    public static IReadOnlyList<CorpusScenario> Shared { get; } =
    [
        new("shapes", engine => Shapes(engine, properties: null)),
        new("collections", engine => Collections(engine, settings: null)),
        new("collections-no-pool", engine => Collections(engine, ArrayPoolOff)),
        new("tokens", engine => Tokens(engine, settings: null)),
        new("placement", Placement),
        new("converters", engine => Converters(engine, settings: null)),
        new("nodatime", NodaTime),
        new("json", Json),
        new("diagnostics", Diagnostics),
        new("lists", engine => Lists(engine, settings: null)),
        new("lists-no-padding", ListsWithoutPadding),
        new("repository-connection-string", engine => RepositoryOfConnectionString(engine, settings: null)),
        new("repository-data-source", engine => RepositoryOfDataSource(engine, settings: null)),
        new("repository-factory", engine => RepositoryOfFactory(engine, settings: null)),
        new("repository-borrowed", engine => RepositoryOfBorrowed(engine, settings: null)),
        new(
            "public-exceptions",
            engine =>
                Shapes(
                    engine,
                    new Dictionary<string, string?>(StringComparer.Ordinal) { [PublicExceptions.PropertyName] = "true" }
                )
        ),
        new("shapes-sync", engine => Shapes(engine, properties: null, MethodTypeSync)),
        new("shapes-both", engine => Shapes(engine, properties: null, MethodTypeBoth)),
        new("collections-sync", engine => Collections(engine, MethodTypeSync)),
        new("collections-both", engine => Collections(engine, MethodTypeBoth)),
        new("tokens-sync", engine => Tokens(engine, MethodTypeSync)),
        new("lists-sync", engine => Lists(engine, MethodTypeSync)),
        new("converters-sync", engine => Converters(engine, MethodTypeSync)),
        new("repository-connection-string-sync", engine => RepositoryOfConnectionString(engine, MethodTypeSync)),
        new("repository-connection-string-both", engine => RepositoryOfConnectionString(engine, MethodTypeBoth)),
        new("repository-data-source-sync", engine => RepositoryOfDataSource(engine, MethodTypeSync)),
        new("repository-borrowed-sync", engine => RepositoryOfBorrowed(engine, MethodTypeSync)),
        new("repository-pair-both", engine => RepositoryOfPair(engine, MethodTypeBoth)),
        new("collection-method-sync", engine => CollectionMethod(engine, MethodTypeSync)),
        new("collection-method-both", engine => CollectionMethod(engine, MethodTypeBoth, withStream: true)),
        new("shapes-caller-opens", engine => Shapes(engine, properties: null, OpenConnectionOff)),
        new("collections-caller-opens", engine => Collections(engine, OpenConnectionOff)),
        new(
            "repository-factory-caller-opens",
            engine => RepositoryOfFactory(engine, OpenConnectionOff, collectionMethod: true)
        ),
        new(
            "repository-borrowed-caller-opens",
            engine => RepositoryOfBorrowed(engine, OpenConnectionOff, collectionMethod: true)
        ),
        new(
            "collection-method-caller-opens",
            engine => CollectionMethod(engine, OpenConnectionOffMethodTypeBoth, withStream: true)
        ),
    ];

    public static IReadOnlyList<(string Name, CorpusEngine Engine, CorpusScenario Scenario)> Cases { get; } =
        ListCases();

    public static GeneratorRun RunCase(string name)
    {
        foreach (var (caseName, engine, scenario) in Cases)
        {
            if (string.Equals(caseName, name, StringComparison.Ordinal))
            {
                return scenario.Run(engine);
            }
        }

        foreach (var (caseName, run) in UnreleasedOff)
        {
            if (string.Equals(caseName, name, StringComparison.Ordinal))
            {
                return run();
            }
        }

        throw new ArgumentException($"The corpus has no case {name}.", nameof(name));
    }

    private static List<(string Name, CorpusEngine Engine, CorpusScenario Scenario)> ListCases() =>
        ListCases(CorpusEngine.All);

    // The cases of the engines: each one's shared scenarios that its Shares names, or all, and then its own.
    internal static List<(string Name, CorpusEngine Engine, CorpusScenario Scenario)> ListCases(
        IEnumerable<CorpusEngine> engines
    )
    {
        var cases = new List<(string, CorpusEngine, CorpusScenario)>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var engine in engines)
        {
            if (engine.Shares is not null)
            {
                foreach (var share in engine.Shares)
                {
                    if (!Shared.Any(scenario => string.Equals(scenario.Name, share, StringComparison.Ordinal)))
                    {
                        throw new InvalidOperationException(
                            $"The engine {engine.Name} shares {share}, which is no shared scenario."
                        );
                    }
                }
            }

            var shared = engine.Shares is null
                ? Shared
                : [.. Shared.Where(scenario => engine.Shares.Contains(scenario.Name, StringComparer.Ordinal))];
            foreach (var scenario in shared.Concat(engine.OwnScenarios))
            {
                var name = engine.Name + "/" + scenario.Name;
                if (!names.Add(name))
                {
                    throw new InvalidOperationException($"The corpus has two cases named {name}.");
                }

                cases.Add((name, engine, scenario));
            }
        }

        return cases;
    }

    // A query of each shape a method returns: none, a row count, one row, one row or none, and many rows, with and
    // without parameters, and many rows in the default collection.  An entry lists its parameters in the order the SQL
    // has them, as the tool writes it.  The properties are what MSBuild tells the generator: public-exceptions runs
    // these queries with the exceptions public.
    private static GeneratorRun Shapes(
        CorpusEngine engine,
        IReadOnlyDictionary<string, string?>? properties,
        string? settings = null
    )
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            """
            -- name: Touch -> none
            UPDATE users SET seen = 1;
            -- name: Rename -> none
            UPDATE users SET name = @name WHERE id = @id;
            -- name: CountUsers -> rowcount
            DELETE FROM users WHERE id = @id;
            -- name: GetUser -> one
            SELECT id, name FROM users WHERE id = @id;
            -- name: FindUser -> one-optional
            SELECT id, name FROM users WHERE id = @id;
            -- name: FirstUser -> one
            SELECT id, name FROM users ORDER BY id;
            -- name: ListUsers
            SELECT id, name FROM users WHERE id > @id;
            -- name: ListAll -> many
            SELECT id, name FROM users;

            """
        );
        var id = IdParameter(engine);
        SidecarParameter[] none = [];
        var columns = IdAndName(engine);
        return engine.Run(
            [new SourceFile(GeneratorHarness.SourcePath, MethodRuns.Source)],
            [
                file,
                Sidecars.Of(
                    file,
                    engine.Entry(file, "Touch", none, null),
                    engine.Entry(
                        file,
                        "Rename",
                        [CorpusEngine.Parameter("name", engine.Text, nullable: true), id],
                        null
                    ),
                    engine.Entry(file, "CountUsers", [id], null),
                    engine.Entry(file, "GetUser", [id], columns),
                    engine.Entry(file, "FindUser", [id], columns),
                    engine.Entry(file, "FirstUser", none, columns),
                    engine.Entry(file, "ListUsers", [id], columns),
                    engine.Entry(file, "ListAll", none, columns)
                ),
            ],
            properties: properties,
            settings: settings
        );
    }

    // A query of each shape with the collection method on, under the settings given: none, a row count, one row, one
    // row or none, and many rows, each with the id parameter that a collection method needs, and with withStream a
    // stream, whose collection method reads an array, which under method-type=both has a synchronous one.
    private static GeneratorRun CollectionMethod(CorpusEngine engine, string settings, bool withStream = false)
    {
        const string Stream = """
            -- name: StreamUsers
            -- collection-type: IAsyncEnumerable
            -- generator: collection-method
            SELECT id, name FROM users WHERE id > @id;

            """;
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            (withStream ? Stream : "")
                + """
                -- name: Rename -> none
                -- generator: collection-method
                UPDATE users SET name = @name WHERE id = @id;
                -- name: CountUsers -> rowcount
                -- generator: collection-method
                DELETE FROM users WHERE id = @id;
                -- name: GetUser -> one
                -- generator: collection-method
                SELECT id, name FROM users WHERE id = @id;
                -- name: FindUser -> one-optional
                -- generator: collection-method
                SELECT id, name FROM users WHERE id = @id;
                -- name: ListUsers
                -- generator: collection-method
                SELECT id, name FROM users WHERE id > @id;

                """
        );
        var id = IdParameter(engine);
        var columns = IdAndName(engine);
        SidecarEntry[] streamEntries = withStream ? [engine.Entry(file, "StreamUsers", [id], columns)] : [];
        return engine.Run(
            [new SourceFile(GeneratorHarness.SourcePath, MethodRuns.Source)],
            [
                file,
                Sidecars.Of(
                    file,
                    [
                        .. streamEntries,
                        engine.Entry(
                            file,
                            "Rename",
                            [CorpusEngine.Parameter("name", engine.Text, nullable: true), id],
                            null
                        ),
                        engine.Entry(file, "CountUsers", [id], null),
                        engine.Entry(file, "GetUser", [id], columns),
                        engine.Entry(file, "FindUser", [id], columns),
                        engine.Entry(file, "ListUsers", [id], columns),
                    ]
                ),
            ],
            settings: settings
        );
    }

    // A many query in each collection a method returns, by its -- collection-type: marker, and a second stream with no
    // parameters.  The settings, a JSON object, go over the project's settings file: collections-no-pool turns off the
    // row buffer that the arrays, the lists, the immutable arrays and their interfaces read their rows into.
    private static GeneratorRun Collections(CorpusEngine engine, string? settings)
    {
        string[] kinds =
        [
            "Array",
            "IEnumerable",
            "ICollection",
            "IReadOnlyCollection",
            "IList",
            "IReadOnlyList",
            "List",
            "ImmutableArray",
            "ImmutableList",
            "IImmutableList",
            "IAsyncEnumerable",
        ];
        var text = new StringBuilder();
        foreach (var kind in kinds)
        {
            _ = text.Append("-- name: ListAs")
                .Append(kind)
                .Append("\n-- collection-type: ")
                .Append(kind)
                .Append("\nSELECT id, name FROM users WHERE id > @id;\n");
        }

        _ = text.Append("-- name: StreamAll\n-- collection-type: IAsyncEnumerable\nSELECT id, name FROM users;\n");
        var file = new SqlFile(GeneratorHarness.UsersPath, text.ToString());
        SidecarParameter[] id = [IdParameter(engine)];
        var columns = IdAndName(engine);
        var entries = kinds
            .Select(kind => engine.Entry(file, "ListAs" + kind, id, columns))
            .Append(engine.Entry(file, "StreamAll", [], columns))
            .ToArray();
        return engine.Run(
            [new SourceFile(GeneratorHarness.SourcePath, MethodRuns.Source)],
            [file, Sidecars.Of(file, entries)],
            settings: settings
        );
    }

    // The parameter most queries take: id, an Int that cannot be null.
    private static SidecarParameter IdParameter(CorpusEngine engine) =>
        CorpusEngine.Parameter("id", engine.Int, nullable: false);

    // The columns most queries read: id, an Int that cannot be null, and name, a Text that can.
    private static SidecarColumn[] IdAndName(CorpusEngine engine) =>
        [CorpusEngine.Column("id", engine.Int), CorpusEngine.Column("name", engine.Text, nullable: true)];
}
