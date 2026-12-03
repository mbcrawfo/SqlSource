// Shared: tests/SqlSource.Tests.RoslynFloor compiles this file again, on Roslyn 4.14.0.  See AGENTS.md beside it.

using System;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.CodeAnalysis;
using Shouldly;
using SqlSource.Generation;
using SqlSource.Generation.Converters;
using SqlSource.Generation.Methods;
using SqlSource.Generation.Types;
using SqlSource.Settings;
using SqlSource.Settings.Libraries;
using SqlSource.Snapshot;
using SqlSource.Testing.Generator;
using SqlSource.Testing.Snapshot;
using Xunit;
using static SqlSource.Testing.Generator.ModelRuns;

namespace SqlSource.Tests.Generator;

// The library map, step 4 of a column's type: below a -- column: marker, a column type and the type override, above the
// base map, for a library that is on for the query by its level of markers and settings files, or by the engine's
// default when none says.  Each run is under postgres on Npgsql 10, or, for a test of SQL Server, under mssql on
// SqlClient 7, with an entry written for each query's current hash, and NodaTime and its Npgsql plugin when it says
// so.  Typing runs once for a file, whatever the output of the types that claim it, so a property of a library row
// keeps beside it the type it would have without the library.
public sealed class LibraryTypeTests
{
    private const string Instant = "global::NodaTime.Instant";

    private const string DateTime = "global::System.DateTime";

    private const string DateTimeOffset = "global::System.DateTimeOffset";

    // The settings file of the folder of GeneratorHarness.UsersPath.
    private static readonly string FolderSettingsPath = GeneratorHarness.PathOf("sqlsource.json");

    private const string ListEvents = "-- name: ListEvents\nSELECT at FROM events;\n";

    private const string Geometry = "global::NetTopologySuite.Geometries.Geometry";

    private const string ListShapes = "-- name: ListShapes\nSELECT shape FROM maps;\n";

    // The project at Models, which the run would have at Methods.
    private const string AtModels = /*lang=json,strict*/
        """{"output": "Models"}""";

    // SQLSRC246 of ListShapes's column shape, PostGIS's geometry of public, whose help names the plugin.
    private const string ShapeHasNoCSharpType =
        $"SQLSRC246 {GeneratorHarness.UsersPath}(1,10)-(1,20): The column 'shape' has the type 'geometry', which "
        + "SqlSource cannot give a C# type.  Reference Npgsql.NetTopologySuite to read it as NetTopologySuite's "
        + "Geometry in a methods or repository query, or map it with the type override, as "
        + "public.geometry=<a C# type>.";

    private const string ListPlaces = "-- name: ListPlaces\nSELECT place, shape FROM places;\n";

    // SQLSRC246 of ListPlaces's column place, SQL Server's geography, whose help names NetTopologySuite's package.
    private const string PlaceHasNoCSharpType =
        $"SQLSRC246 {GeneratorHarness.UsersPath}(1,10)-(1,20): The column 'place' has the type 'geography', which "
        + "SqlSource cannot give a C# type.  Reference NetTopologySuite.IO.SqlServerBytes, with NetTopologySuite "
        + "2.5.0 or later, and turn the netTopologySuite library on, to read it as NetTopologySuite's Geometry in a "
        + "methods or repository query, or reference the package Microsoft.SqlServer.Types and map it with the type "
        + "override, as geography=Microsoft.SqlServer.Types.SqlGeography.";

    private static readonly PostgresType Timestamptz = Catalog("timestamptz") with
    {
        Name = "timestamp with time zone",
    };

    private static readonly SidecarOrigin EventsAt = new("public", "events", "at");

    // PostGIS's geometry, in public, and a domain over it.
    private static readonly PostgresType PostgisGeometry = Postgis("public", "geometry");

    private static readonly PostgresType AreaDomain = TestSidecars.Postgres(
        name: "area",
        kind: SidecarValues.Kind.Domain,
        schema: "public",
        internalName: "area",
        baseType: PostgisGeometry
    );

    // What the base map gives timestamptz, with no place.
    private static readonly PropertyType DateTimeOfTheMap = new(
        DateTime,
        true,
        true,
        EquatableArray<string>.Empty,
        "timestamptz",
        null
    );

    // What NodaTime's row gives it, a place of its own whose database side is the base map's type, with the base map's
    // type beside it.
    private static readonly PropertyType InstantOfTheLibrary = new(
        Instant,
        true,
        true,
        EquatableArray<string>.Empty,
        "timestamptz",
        "the NodaTime library",
        new DatabaseType(DateTime, true, false),
        Library: SqlLibrary.NodaTime,
        WithoutLibrary: DateTimeOfTheMap
    );

    // Npgsql, NetTopologySuite and its plugin, which turn the library on by default.
    private static MetadataReference[] WithNetTopologySuite =>
        [
            NpgsqlReferences.Npgsql10,
            LibraryReferences.NetTopologySuite("2.6.0"),
            LibraryReferences.NpgsqlNetTopologySuite("10.0.3"),
        ];

    // SqlClient, NetTopologySuite and its reader and writer of SQL Server's bytes, with which the library can be on
    // under mssql.
    private static MetadataReference[] WithSqlServerBytes =>
        [
            SqlClientReferences.SqlClient7,
            LibraryReferences.NetTopologySuite("2.6.0"),
            LibraryReferences.SqlServerBytes("2.1.0"),
        ];

    // Npgsql, NodaTime and the plugin, which turn the library on by default.
    private static MetadataReference[] WithThePlugin =>
        [NpgsqlReferences.Npgsql10, LibraryReferences.NodaTime("3.3.7"), LibraryReferences.NpgsqlNodaTime("10.0.3")];

    [Fact]
    public void Run_DetectedPluginReferenced_TimestamptzIsInstant()
    {
        var file = new SqlFile(GeneratorHarness.UsersPath, ListEvents);

        var run = MethodRuns.Run(file, [EventsEntry(file)], references: WithThePlugin);

        run.ShouldBeClean();
        StepOutputs.ColumnsOf(run).ShouldBe([InstantOfTheLibrary]);
        QueryOf(run).UnavailableLibraries.ShouldBeEmpty();
        // The plugin reads the type, so the method reads it as it is, with no conversion.
        run.Sources[MethodRuns.MethodsFile].ShouldContain("reader.GetFieldValue<global::NodaTime.Instant>(0)");
    }

    // Typing does not know the output, so a query at Models is typed the same, and its models pick by the output.
    [Fact]
    public void Run_DetectedPluginReferencedAtModels_TimestamptzIsInstant()
    {
        var file = new SqlFile(GeneratorHarness.UsersPath, ListEvents);

        var run = Run(Source, [file, Sidecars.Of(file, EventsEntry(file))], references: WithThePlugin);

        run.ShouldBeClean();
        var column = StepOutputs.ColumnsOf(run).ShouldHaveSingleItem();
        column.ShouldBe(InstantOfTheLibrary);
        column.WithoutLibrary.ShouldNotBeNull().Text.ShouldBe(DateTime);
    }

    // NodaTime alone is not enough on PostgreSQL: the driver reads its types only through the plugin.
    [Fact]
    public void Run_NotDetectedNoPlugin_TimestamptzIsDateTime()
    {
        var run = RunEvents(ListEvents, [NpgsqlReferences.Npgsql10, LibraryReferences.NodaTime("3.3.7")]);

        run.ShouldBeClean();
        StepOutputs.ColumnsOf(run).ShouldBe([DateTimeOfTheMap]);
        QueryOf(run).UnavailableLibraries.ShouldBeEmpty();
    }

    [Fact]
    public void Run_SettingsFileOff_TurnsADetectedLibraryOff()
    {
        var run = RunEvents(ListEvents, WithThePlugin, NodaTimeIs("off"));

        run.ShouldBeClean();
        StepOutputs.ColumnsOf(run).ShouldBe([DateTimeOfTheMap]);
    }

    [Fact]
    public void Run_HeaderOnOverSettingsFileOff_TurnsTheLibraryOn()
    {
        var run = RunEvents("-- library-types: nodatime=on\n\n" + ListEvents, WithThePlugin, NodaTimeIs("off"));

        run.ShouldBeClean();
        StepOutputs.ColumnsOf(run).ShouldBe([InstantOfTheLibrary]);
    }

    // The query's marker turns the library off for that query alone, and the other query of the file keeps its
    // header's.
    [Fact]
    public void Run_QueryOffOverHeaderOn_TurnsTheLibraryOffForThatQueryAlone()
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- library-types: nodatime=on\n\n-- name: ListEvents\n-- library-types: nodatime=off\n"
                + "SELECT at FROM events;\n\n-- name: ListOthers\nSELECT at FROM events;\n"
        );

        var run = MethodRuns.Run(
            file,
            [EventsEntry(file), EventsEntry(file, "ListOthers")],
            references: WithThePlugin,
            settings: NodaTimeIs("off")
        );

        run.ShouldBeClean();
        StepOutputs.ColumnsOf(run, "ListEvents").ShouldBe([DateTimeOfTheMap]);
        StepOutputs.ColumnsOf(run, "ListOthers").ShouldBe([InstantOfTheLibrary]);
    }

    // A nearer default takes the library out of the farther levels, so the engine's default applies: detection, which
    // finds the plugin.
    [Fact]
    public void Run_DefaultHidingAFartherOff_GivesDetection()
    {
        var run = RunEvents(ListEvents, WithThePlugin, NodaTimeIs("off"), folderFile: NodaTimeIs("default"));

        run.ShouldBeClean();
        StepOutputs.ColumnsOf(run).ShouldBe([InstantOfTheLibrary]);
    }

    [Fact]
    public void Run_NearerSettingsFileOverFarther_Wins()
    {
        var run = RunEvents(ListEvents, WithThePlugin, NodaTimeIs("on"), folderFile: NodaTimeIs("off"));

        run.ShouldBeClean();
        StepOutputs.ColumnsOf(run).ShouldBe([DateTimeOfTheMap]);
    }

    // Each one alone chooses the column's type over the library, which is on.
    [Theory]
    [InlineData("columnMarker")]
    [InlineData("columnType")]
    [InlineData("typeOverride")]
    public void Run_ColumnMarkerColumnTypeAndOverride_WinOverTheLibrary(string chooser)
    {
        var text =
            chooser == "columnMarker"
                ? "-- name: ListEvents\n-- column: at -> System.DateTimeOffset\nSELECT at FROM events;\n"
                : ListEvents;
        var settings = chooser switch
        {
            "columnType" => Settings("columnTypes", new JsonObject { ["events.at"] = "System.DateTimeOffset" }),
            "typeOverride" => Settings("typeOverrides", new JsonObject { ["timestamptz"] = "System.DateTimeOffset" }),
            _ => null,
        };

        var run = RunEvents(text, WithThePlugin, settings);

        run.ShouldBeClean();
        var column = StepOutputs.ColumnsOf(run).ShouldHaveSingleItem();
        column.Text.ShouldBe(DateTimeOffset);
        _ = column.Place.ShouldNotBeNull();
        column.Library.ShouldBeNull();
        column.WithoutLibrary.ShouldBeNull();
    }

    // The parameter's marker chooses its type; the column, which nothing chooses, has the library's.
    [Fact]
    public void Run_ParamMarker_WinsOverTheLibrary()
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- name: ListEvents\n-- param: @since -> System.DateTimeOffset\nSELECT at FROM events WHERE at > @since;\n"
        );
        var entry = Entry(
            file,
            "ListEvents",
            [Parameter("since", Timestamptz)],
            [Column("at", Timestamptz, origin: EventsAt)]
        );

        var run = Run(Source, [file, Sidecars.Of(file, entry)], references: WithThePlugin);

        run.ShouldBeClean();
        var query = QueryOf(run);
        var parameter = query.Parameters.ShouldHaveSingleItem();
        parameter.Text.ShouldBe(DateTimeOffset);
        parameter.Library.ShouldBeNull();
        parameter.WithoutLibrary.ShouldBeNull();
        query.Columns.ShouldNotBeNull().ShouldBe([InstantOfTheLibrary]);
    }

    // A parameter that nothing chooses a type for has the library's, as a column has.
    [Fact]
    public void Run_DetectedPluginReferenced_ParameterIsInstant()
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- name: ListEvents\nSELECT at FROM events WHERE at > @since;\n"
        );
        var entry = Entry(
            file,
            "ListEvents",
            [Parameter("since", Timestamptz)],
            [Column("at", Timestamptz, origin: EventsAt)]
        );

        var run = MethodRuns.Run(file, [entry], references: WithThePlugin);

        run.ShouldBeClean();
        QueryOf(run).Parameters.ShouldBe([InstantOfTheLibrary]);
    }

    // An array of a library's type is its element's with [], beside the base map's array.
    [Fact]
    public void Run_DetectedPluginReferenced_ArrayIsOfTheElementsType()
    {
        var file = new SqlFile(GeneratorHarness.UsersPath, ListEvents);
        var entry = Entry(file, "ListEvents", [], [Column("at", ArrayOf(Timestamptz, "_timestamptz"))]);

        var run = Run(Source, [file, Sidecars.Of(file, entry)], references: WithThePlugin);

        run.ShouldBeClean();
        var column = StepOutputs.ColumnsOf(run).ShouldHaveSingleItem();
        column.Text.ShouldBe(Instant + "[]");
        column.Library.ShouldBe(SqlLibrary.NodaTime);
        column.WithoutLibrary.ShouldNotBeNull().Text.ShouldBe(DateTime + "[]");
    }

    // An assembly with NodaTime's and the plugin's types and no Npgsql: tstzrange has the library's row, while the base
    // map, with no driver, has no C# type for it.  The base map's failure is the query's, and the row is not used.
    [Fact]
    public void Run_DetectedBaseMapFails_TheBaseMapsErrorIsTheQuerys()
    {
        var file = new SqlFile(GeneratorHarness.UsersPath, ListEvents);
        var range = Catalog("tstzrange", SidecarValues.Kind.Range, Timestamptz);
        var entry = Entry(file, "ListEvents", [], [Column("during", range)]);

        var run = Run(
            Source,
            [file, Sidecars.Of(file, entry)],
            references: [LibraryReferences.Synthetic("3.3.0.0", nodaTimeTypes: true, pluginExtensions: true)]
        );

        run.CompilationErrors.ShouldBeEmpty();
        run.Diagnostics.ShouldContain(diagnostic => diagnostic.StartsWith("SQLSRC249 ", StringComparison.Ordinal));
        run.Diagnostics.ShouldNotContain(diagnostic => diagnostic.Contains("NodaTime", StringComparison.Ordinal));
        StepOutputs.Single<FileTypes>(run, TrackingNames.FileTypes).Queries.ShouldBeEmpty();
    }

    // On, though the plugin is missing: the query keeps the base map's types, and the entry that says on is recorded.
    [Fact]
    public void Run_OnWithoutPlugin_KeepsTheBaseTypesAndRecordsTheEntry()
    {
        var run = RunEvents(ListEvents, [NpgsqlReferences.Npgsql10], NodaTimeIs("on"));

        run.CompilationErrors.ShouldBeEmpty();
        var query = QueryOf(run);
        query.Columns.ShouldNotBeNull().ShouldBe([DateTimeOfTheMap]);
        var entry = query.UnavailableLibraries.ShouldHaveSingleItem();
        entry.Library.ShouldBe(SqlLibrary.NodaTime);
        entry.State.ShouldBe(LibraryState.On);
        entry.Place.Kind.ShouldBe(SettingPlaceKind.SettingsFile);
        entry.Place.Path.ShouldBe(GeneratorHarness.ProjectSettingsPath);
    }

    // SQL Server has NodaTime's rows, and the library is on only when something says so.
    [Fact]
    public void Run_SqlServerNodaTimeOn_GivesMethodsModelsNodaTimeTypes()
    {
        var run = RunDates(
            "-- library-types: nodatime=on\n\n-- name: ListDates\nSELECT d FROM dates;\n",
            [SqlClientReferences.SqlClient7, LibraryReferences.NodaTime("3.3.7")]
        );

        run.ShouldBeClean();
        var column = QueryOf(run).Columns.ShouldNotBeNull().ShouldHaveSingleItem();
        column.Text.ShouldBe("global::NodaTime.LocalDate");
        column.Library.ShouldBe(SqlLibrary.NodaTime);
        run.Sources[ModelFiles(run).ShouldHaveSingleItem()].ShouldContain("(global::NodaTime.LocalDate? D);");
        run.Sources[MethodRuns.MethodsFile].ShouldContain("global::NodaTime.LocalDate");
    }

    [Fact]
    public void Run_SqlServerNodaTimeOn_ModelsClaimKeepsDateTime()
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- output: models\n-- library-types: nodatime=on\n\n-- name: ListDates\nSELECT d FROM dates;\n"
        );

        var run = MethodRuns.RunSqlServer(
            file,
            [DatesEntry(file)],
            references: [SqlClientReferences.SqlClient7, LibraryReferences.NodaTime("3.3.7")]
        );

        run.ShouldBeClean();
        var model = ModelFiles(run).ShouldHaveSingleItem();
        run.Sources[model].ShouldContain("(" + DateTime + "? D);");
        run.Sources[model].ShouldNotContain("NodaTime");
    }

    [Fact]
    public void Run_SqlServerNodaTimeDefault_IsOff()
    {
        var run = RunDates(
            "-- name: ListDates\nSELECT d FROM dates;\n",
            [SqlClientReferences.SqlClient7, LibraryReferences.NodaTime("3.3.7")]
        );

        run.ShouldBeClean();
        var column = QueryOf(run).Columns.ShouldNotBeNull().ShouldHaveSingleItem();
        column.Text.ShouldBe(DateTime);
        column.Library.ShouldBeNull();
        run.Sources[ModelFiles(run).ShouldHaveSingleItem()].ShouldContain("(" + DateTime + "? D);");
    }

    [Fact]
    public void Run_SqlServerNodaTimeOnWithoutNodaTime_RecordsTheEntry()
    {
        var run = RunOrders([SqlClientReferences.SqlClient7]);

        run.CompilationErrors.ShouldBeEmpty();
        var query = QueryOf(run);
        query.Columns.ShouldNotBeNull().ShouldHaveSingleItem().Text.ShouldBe(DateTime);
        var entry = query.UnavailableLibraries.ShouldHaveSingleItem();
        entry.Library.ShouldBe(SqlLibrary.NodaTime);
        entry.State.ShouldBe(LibraryState.On);
    }

    // Every row of NodaTime's, as a parameter and a column that can and cannot be null, and an array of one, compile
    // with no error and no warning in what is generated, against the newest Npgsql, plugin and NodaTime and
    // the oldest.
    [Theory]
    [InlineData("10.0.3", "3.3.7", true)]
    [InlineData("8.0.3", "3.1.9", false)]
    public void Run_MethodsNodaTime_CompilesWithoutWarnings(string npgsql, string nodaTime, bool newest)
    {
        var tstz = Timestamptz;
        var tsrange = Catalog("tsrange", SidecarValues.Kind.Range, Catalog("timestamp"));
        var daterange = Catalog("daterange", SidecarValues.Kind.Range, Catalog("date"));
        var tstzrange = Catalog("tstzrange", SidecarValues.Kind.Range, tstz);
        static PostgresType Multi(PostgresType range) =>
            TestSidecars.Postgres(
                name: range.Name.Replace("range", "multirange", StringComparison.Ordinal),
                kind: SidecarValues.Kind.Multirange,
                internalName: range.InternalName.Replace("range", "multirange", StringComparison.Ordinal),
                subtype: range
            );

        PostgresType[] types =
        [
            tstz,
            Catalog("timestamp"),
            Catalog("date"),
            Catalog("time"),
            Catalog("timetz"),
            Catalog("interval"),
            tstzrange,
            tsrange,
            daterange,
            Multi(tstzrange),
            Multi(tsrange),
            Multi(daterange),
            ArrayOf(tstz, "_timestamptz"),
        ];
        var names = types
            .Select((_, index) => "v" + index.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .ToArray();
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- name: Everything\nSELECT 1 WHERE "
                + string.Join(
                    " AND ",
                    names.Select(name => "@" + name + " IS NOT NULL AND @maybe_" + name + " IS NULL")
                )
                + ";\n"
        );
        // In the order of the SQL, as the tool writes them: each name, then the one that can be null.
        SidecarParameter[] parameters =
        [
            .. types.SelectMany(
                (type, index) =>
                {
                    var bound = type with { BindName = type.InternalName.TrimStart('_') };
                    return new[]
                    {
                        Parameter(names[index], bound, false),
                        Parameter("maybe_" + names[index], bound, true),
                    };
                }
            ),
        ];
        SidecarColumn[] columns =
        [
            .. types.Select((type, index) => Column(names[index], type, false)),
            .. types.Select((type, index) => Column("maybe_" + names[index], type, true)),
        ];

        var run = MethodRuns.Run(
            file,
            [Entry(file, "Everything", parameters, columns)],
            references:
            [
                newest ? NpgsqlReferences.Npgsql10 : NpgsqlReferences.Npgsql8,
                LibraryReferences.NodaTime(nodaTime),
                LibraryReferences.NpgsqlNodaTime(npgsql),
            ]
        );

        run.ShouldBeClean();
        var methods = run.Sources[MethodRuns.MethodsFile];
        methods.ShouldContain(Instant);
        methods.ShouldContain("global::NpgsqlTypes.NpgsqlRange<global::NodaTime.LocalDate>[]");
    }

    // A project's converter between Instant and another type leaves the plugin's row to the driver, with no error.
    [Fact]
    public void Run_PluginRowWithAProjectConverterOfAnotherType_HasNoError()
    {
        const string Source = """
            using SqlSource;

            namespace App
            {
                [SqlSourceGenerate(Source = ".")]
                public partial class Sample;

                public static class Moments
                {
                    [SqlSourceConverter]
                    public static global::System.DateTimeOffset ToOffset(global::NodaTime.Instant value) =>
                        value.ToDateTimeOffset();

                    [SqlSourceConverter]
                    public static global::NodaTime.Instant FromOffset(global::System.DateTimeOffset value) =>
                        global::NodaTime.Instant.FromDateTimeOffset(value);
                }
            }
            """;
        var file = new SqlFile(GeneratorHarness.UsersPath, ListEvents);

        var run = MethodRuns.Run(file, [EventsEntry(file)], Source, WithThePlugin);

        run.ShouldBeClean();
        run.Sources[MethodRuns.MethodsFile].ShouldContain("reader.GetFieldValue<" + Instant + ">(0)");
    }

    // NodaTime without its plugin on PostgreSQL: an override to Instant goes to the driver, since NodaTime's edges
    // serve SQL Server alone, and no class of conversions is written.
    [Fact]
    public void Run_InstantOverrideWithoutThePlugin_KeepsTheDriversRead()
    {
        var run = RunEvents(
            ListEvents,
            [NpgsqlReferences.Npgsql10, LibraryReferences.NodaTime("3.3.7")],
            Settings("typeOverrides", new JsonObject { ["timestamptz"] = "NodaTime.Instant" })
        );

        run.ShouldBeClean();
        run.Sources[MethodRuns.MethodsFile].ShouldContain("reader.GetFieldValue<" + Instant + ">(0)");
        run.Sources.Keys.ShouldNotContain(LibraryConverters.HintNameOf(SqlLibrary.NodaTime));
    }

    private const string JsonElement = "global::System.Text.Json.JsonElement";

    // JSON in a query, with Npgsql 10 and the runtime's System.Text.Json: json, jsonb and an array of jsonb as columns
    // and parameters, and the types that are not JSON as the same.
    [Theory]
    [InlineData("json", JsonElement, "the System.Text.Json library")]
    [InlineData("jsonb", JsonElement, "the System.Text.Json library")]
    [InlineData("_jsonb", JsonElement + "[]", null)]
    [InlineData("jsonpath", "string", null)]
    [InlineData("xml", "string", null)]
    public void Type_JsonOn_GivesJsonElement(string internalName, string expected, string? place)
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- library-types: json=on\n\n-- name: ListDocs\nSELECT doc FROM docs WHERE doc = @doc;\n"
        );
        var type = internalName == "_jsonb" ? ArrayOf(Catalog("jsonb"), "_jsonb") : Catalog(internalName);
        var entry = Entry(file, "ListDocs", [Parameter("doc", type)], [Column("doc", type)]);

        var run = MethodRuns.Run(file, [entry], references: [NpgsqlReferences.Npgsql10]);

        run.ShouldBeClean();
        var query = QueryOf(run);
        var column = query.Columns.ShouldNotBeNull().ShouldHaveSingleItem();
        var parameter = query.Parameters.ShouldHaveSingleItem();
        column.Text.ShouldBe(expected);
        parameter.Text.ShouldBe(expected);
        column.Library.ShouldBe(expected.StartsWith(JsonElement, StringComparison.Ordinal) ? SqlLibrary.Json : null);
        if (place is not null)
        {
            column.Place.ShouldBe(place);
            parameter.Place.ShouldBe(place);
        }
    }

    [Theory]
    [InlineData("json", JsonElement)]
    [InlineData("nvarchar", "string")]
    public void Type_JsonOnSqlServer_GivesJsonElementForJson(string name, string expected)
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- library-types: json=on\n\n-- name: ListDocs\nSELECT doc FROM docs WHERE doc = @doc;\n"
        );
        var type = TestSidecars.SqlServer(name, -1);
        var entry = MethodRuns.SqlServerEntry(
            file,
            "ListDocs",
            [TestSidecars.Parameter(0, "doc", type, nullable: true)],
            [TestSidecars.Column(0, "doc", type, nullable: true)]
        );

        var run = MethodRuns.RunSqlServer(file, [entry], references: [SqlClientReferences.SqlClient7]);

        run.ShouldBeClean();
        var query = QueryOf(run);
        query.Columns.ShouldNotBeNull().ShouldHaveSingleItem().Text.ShouldBe(expected);
        query.Parameters.ShouldHaveSingleItem().Text.ShouldBe(expected);
    }

    // No setting: JSON stays a string, though System.Text.Json is referenced.
    [Fact]
    public void Type_JsonUnset_KeepsString()
    {
        var file = new SqlFile(GeneratorHarness.UsersPath, "-- name: ListDocs\nSELECT doc FROM docs;\n");
        var postgres = MethodRuns.Run(
            file,
            [Entry(file, "ListDocs", [], [Column("doc", Catalog("jsonb"))])],
            references: [NpgsqlReferences.Npgsql10]
        );
        var sqlServerType = TestSidecars.SqlServer("json", -1);
        var sqlServer = MethodRuns.RunSqlServer(
            file,
            [MethodRuns.SqlServerEntry(file, "ListDocs", [], [TestSidecars.Column(0, "doc", sqlServerType)])],
            references: [SqlClientReferences.SqlClient7]
        );

        postgres.ShouldBeClean();
        sqlServer.ShouldBeClean();
        var columns = new[] { QueryOf(postgres).Columns, QueryOf(sqlServer).Columns };
        foreach (var column in columns)
        {
            var only = column.ShouldNotBeNull().ShouldHaveSingleItem();
            only.Text.ShouldBe("string");
            only.Library.ShouldBeNull();
        }
    }

    // Both libraries on in one query: each column takes its own library's type.
    [Fact]
    public void Type_JsonAndNodaTimeOn_GivesBoth()
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- library-types: json=on nodatime=on\n\n-- name: ListEvents\nSELECT at, doc FROM events;\n"
        );
        var entry = Entry(
            file,
            "ListEvents",
            [],
            [Column("at", Timestamptz, origin: EventsAt), Column("doc", Catalog("jsonb"))]
        );

        var run = MethodRuns.Run(file, [entry], references: WithThePlugin);

        run.ShouldBeClean();
        var columns = QueryOf(run).Columns.ShouldNotBeNull();
        columns.Count.ShouldBe(2);
        columns[0].Text.ShouldBe(Instant);
        columns[0].Library.ShouldBe(SqlLibrary.NodaTime);
        columns[1].Text.ShouldBe(JsonElement);
        columns[1].Library.ShouldBe(SqlLibrary.Json);
    }

    // The libraries a type's queries use, each once, in the order of the libraries and not of the columns.
    [Fact]
    public void Run_JsonAndNodaTimeOnInOneQuery_UsesBothInTheOrderOfTheLibraries()
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- library-types: json=on nodatime=on\n\n-- name: ListEvents\nSELECT doc, at FROM events;\n"
        );
        var entry = Entry(
            file,
            "ListEvents",
            [],
            [Column("doc", Catalog("jsonb")), Column("at", Timestamptz, origin: EventsAt)]
        );

        var run = MethodRuns.Run(file, [entry], references: WithThePlugin);

        run.ShouldBeClean();
        StepOutputs
            .Single<TypeMethods>(run, TrackingNames.TypeMethods)
            .UsedLibraries.ShouldBe([
                new LibraryUse(SqlLibrary.NodaTime, DatabaseEngine.PostgreSql),
                new LibraryUse(SqlLibrary.Json, DatabaseEngine.PostgreSql),
            ]);
    }

    // A library's type that only a parameter has is a use of the library too.
    [Fact]
    public void Run_NodaTimeParameterOnly_UsesNodaTime()
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            "-- name: CountEvents -> one\nSELECT count(*) AS n FROM events WHERE at > @since;\n"
        );
        var entry = Entry(file, "CountEvents", [Parameter("since", Timestamptz)], [Column("n")]);

        var run = MethodRuns.Run(file, [entry], references: WithThePlugin);

        run.ShouldBeClean();
        run.Sources[MethodRuns.MethodsFile].ShouldContain("global::NodaTime.Instant");
        StepOutputs
            .Single<TypeMethods>(run, TrackingNames.TypeMethods)
            .UsedLibraries.ShouldBe([new LibraryUse(SqlLibrary.NodaTime, DatabaseEngine.PostgreSql)]);
    }

    // PostGIS's types under NetTopologySuite's row, read by the plugin: a column of geometry, of geography in another
    // schema, of an array of geometry and of a domain over it.  Without the library none has a C# type, so the row
    // stays, with nothing beside it, and the query keeps the failure of its first column for a claim at Models.
    [Fact]
    public void Run_PostgisColumnsInMethods_AreGeometry()
    {
        var file = new SqlFile(GeneratorHarness.UsersPath, ListShapes);
        var entry = Entry(
            file,
            "ListShapes",
            [],
            [
                Column("shape", PostgisGeometry),
                Column("place", Postgis("gis", "geography")),
                Column("shapes", ArrayOf(PostgisGeometry, "_geometry")),
                Column("area", AreaDomain),
            ]
        );

        var run = MethodRuns.Run(file, [entry], references: WithNetTopologySuite);

        run.ShouldBeClean();
        var query = QueryOf(run);
        query
            .Columns.ShouldNotBeNull()
            .Select(column => column.Text)
            .ShouldBe([Geometry, Geometry, Geometry + "[]", Geometry]);
        foreach (var column in query.Columns.Value)
        {
            column.Library.ShouldBe(SqlLibrary.NetTopologySuite);
            column.Place.ShouldBe("the NetTopologySuite library");
            column.WithoutLibrary.ShouldBeNull();
        }

        // The first column's failure, which the file's own diagnostics do not hold.
        var failure = query.WithoutLibraryFailure.ShouldNotBeNull();
        failure.Descriptor.Id.ShouldBe("SQLSRC246");
        failure.Arguments[0].ShouldBe("column 'shape'");
        StepOutputs.Single<FileTypes>(run, TrackingNames.FileTypes).Diagnostics.ShouldBeEmpty();
        run.Sources[ModelFiles(run).ShouldHaveSingleItem()].ShouldContain(Geometry + " Shape");
        run.Sources[MethodRuns.MethodsFile].ShouldContain("reader.GetFieldValue<" + Geometry + ">(0)");
    }

    // Off by the settings file, or not referenced: the column has no C# type, and the help names the plugin.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Run_PostgisWithLibraryOff_Reports246WithTheNewHelp(bool referenced)
    {
        var file = new SqlFile(GeneratorHarness.UsersPath, ListShapes);

        var run = MethodRuns.Run(
            file,
            [ShapesEntry(file)],
            references: referenced ? WithNetTopologySuite : [NpgsqlReferences.Npgsql10],
            settings: referenced ? Settings("libraryTypes", new JsonObject { ["netTopologySuite"] = "off" }) : null
        );

        run.Diagnostics.ShouldBe([ShapeHasNoCSharpType]);
        StepOutputs.Single<FileTypes>(run, TrackingNames.FileTypes).Queries.ShouldBeEmpty();
    }

    // A claim at Models reads no library's type, and the column has no other: the query gets SQLSRC246 and no models,
    // as without the library.
    [Fact]
    public void Run_ModelsClaimOfALibraryOnlyColumn_Reports246AndNoModels()
    {
        var file = new SqlFile(GeneratorHarness.UsersPath, ListShapes);

        var run = MethodRuns.Run(file, [ShapesEntry(file)], references: WithNetTopologySuite, settings: AtModels);

        run.CompilationErrors.ShouldBeEmpty();
        run.Diagnostics.ShouldBe([ShapeHasNoCSharpType]);
        ModelFiles(run).ShouldBeEmpty();
        // Typing does not know the output: the column has the library's type, and the failure is kept beside it.
        QueryOf(run).Columns.ShouldNotBeNull().ShouldHaveSingleItem().Text.ShouldBe(Geometry);
    }

    // Each query of the type that has one reports its own failure.
    [Fact]
    public void Run_ModelsClaimOfTwoLibraryOnlyQueries_Reports246ForEach()
    {
        var file = new SqlFile(
            GeneratorHarness.UsersPath,
            ListShapes + "\n-- name: ListMore\nSELECT shape FROM more;\n"
        );

        var run = MethodRuns.Run(
            file,
            [ShapesEntry(file), Entry(file, "ListMore", [], [Column("shape", PostgisGeometry)])],
            references: WithNetTopologySuite,
            settings: AtModels
        );

        run.Diagnostics.ShouldBe([
            ShapeHasNoCSharpType,
            ShapeHasNoCSharpType.Replace("(1,10)-(1,20)", "(4,10)-(4,18)", StringComparison.Ordinal),
        ]);
        ModelFiles(run).ShouldBeEmpty();
    }

    // The type's own problem takes the place of its models, and so of the failure that stands for them.
    [Fact]
    public void Run_ModelsClaimOfATypeWithADiagnostic_ReportsThatDiagnosticAlone()
    {
        const string NotPartial = """
            using SqlSource;

            namespace App
            {
                [SqlSourceGenerate(Source = ".")]
                public class Rows;
            }
            """;
        var file = new SqlFile(GeneratorHarness.UsersPath, ListShapes);

        var run = MethodRuns.Run(file, [ShapesEntry(file)], NotPartial, WithNetTopologySuite, settings: AtModels);

        run.Problems().ShouldHaveSingleItem().ShouldStartWith("SQLSRC001 ");
        ModelFiles(run).ShouldBeEmpty();
    }

    // The type's first file has no query at Models, so the query that fails is the first read of its file, the second.
    [Fact]
    public void Run_ModelsClaimOfALibraryOnlyColumnInTheSecondFile_Reports246()
    {
        var first = new SqlFile(GeneratorHarness.PathOf("A.sql"), "-- output: sql\n\n-- name: Other\nSELECT 1;\n");
        var second = new SqlFile(GeneratorHarness.UsersPath, ListShapes);

        var run = MethodRuns.Run(
            second,
            [ShapesEntry(second)],
            references: WithNetTopologySuite,
            settings: AtModels,
            otherFiles: [first]
        );

        run.Diagnostics.ShouldBe([ShapeHasNoCSharpType]);
        ModelFiles(run).ShouldBeEmpty();
    }

    // Two types that claim one query at Models each defer the same failure, which is reported once, as typing reported
    // it once.
    [Fact]
    public void Run_TwoModelsClaimsOfALibraryOnlyColumn_Report246Once()
    {
        const string TwoModels = """
            using SqlSource;

            namespace First
            {
                [SqlSourceGenerate(Source = ".")]
                public partial class Rows;
            }

            namespace Second
            {
                [SqlSourceGenerate(Source = ".")]
                public partial class Rows;
            }
            """;
        var file = new SqlFile(GeneratorHarness.UsersPath, ListShapes);

        var run = MethodRuns.Run(file, [ShapesEntry(file)], TwoModels, WithNetTopologySuite, settings: AtModels);

        run.CompilationErrors.ShouldBeEmpty();
        run.Diagnostics.ShouldBe([ShapeHasNoCSharpType]);
        ModelFiles(run).ShouldBeEmpty();
    }

    // The type override names PostGIS's type by its schema, and wins over the library's row: the column is a Point,
    // which the plugin reads, with no library and no failure kept.
    [Fact]
    public void Run_OverrideOfPublicGeometryToPoint_WinsOverTheRow()
    {
        const string Point = "global::NetTopologySuite.Geometries.Point";
        var file = new SqlFile(GeneratorHarness.UsersPath, ListShapes);

        var run = MethodRuns.Run(
            file,
            [ShapesEntry(file)],
            references: WithNetTopologySuite,
            settings: Settings(
                "typeOverrides",
                new JsonObject { ["public.geometry"] = "NetTopologySuite.Geometries.Point" }
            )
        );

        run.ShouldBeClean();
        var query = QueryOf(run);
        var column = query.Columns.ShouldNotBeNull().ShouldHaveSingleItem();
        column.Text.ShouldBe(Point);
        column.Library.ShouldBeNull();
        column.WithoutLibrary.ShouldBeNull();
        query.WithoutLibraryFailure.ShouldBeNull();
        run.Sources[MethodRuns.MethodsFile].ShouldContain("reader.GetFieldValue<" + Point + ">(0)");
    }

    // SQL Server's geography and geometry, CLR types of sys, under NetTopologySuite's row when the library is on, which
    // it is on SQL Server only when something says so.  Without the library neither has a C# type, so the row stays,
    // with nothing beside it, and the query keeps the failure of its first column for a claim at Models.
    [Fact]
    public void Run_SqlServerSpatialWithLibraryOn_IsGeometry()
    {
        var run = RunPlaces(WithSqlServerBytes, NetTopologySuiteIs("on"));

        run.ShouldBeClean();
        var query = QueryOf(run);
        query.Columns.ShouldNotBeNull().Select(column => column.Text).ShouldBe([Geometry, Geometry]);
        query.Columns.Value.Select(column => column.Key).ShouldBe(["geography", "geometry"]);
        foreach (var column in query.Columns.Value)
        {
            column.Library.ShouldBe(SqlLibrary.NetTopologySuite);
            column.Place.ShouldBe("the NetTopologySuite library");
            column.WithoutLibrary.ShouldBeNull();
        }

        var failure = query.WithoutLibraryFailure.ShouldNotBeNull();
        failure.Descriptor.Id.ShouldBe("SQLSRC246");
        failure.Arguments[0].ShouldBe("column 'place'");
        StepOutputs.Single<FileTypes>(run, TrackingNames.FileTypes).Diagnostics.ShouldBeEmpty();
    }

    // Off by default on SQL Server, with the packages or without them: the columns have no C# type, and the help names
    // NetTopologySuite's package and the library as well as Microsoft.SqlServer.Types.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Run_SqlServerSpatialWithLibraryOff_Reports246WithTheNewHelp(bool referenced)
    {
        var run = RunPlaces(referenced ? WithSqlServerBytes : [SqlClientReferences.SqlClient7]);

        run.Diagnostics.ShouldBe([PlaceHasNoCSharpType]);
        StepOutputs.Single<FileTypes>(run, TrackingNames.FileTypes).Queries.ShouldBeEmpty();
    }

    // hierarchyid has no row of NetTopologySuite, and its help names Microsoft.SqlServer.Types alone.
    [Fact]
    public void Run_HierarchyId_KeepsItsHelp()
    {
        var file = new SqlFile(GeneratorHarness.UsersPath, "-- name: ListNodes\nSELECT node FROM tree;\n");
        var entry = MethodRuns.SqlServerEntry(
            file,
            "ListNodes",
            [],
            [TestSidecars.Column(0, "node", SqlServerClr("hierarchyid"), nullable: true)]
        );

        var run = MethodRuns.RunSqlServer(
            file,
            [entry],
            references: WithSqlServerBytes,
            settings: NetTopologySuiteIs("on")
        );

        run.Diagnostics.ShouldBe([
            $"SQLSRC246 {GeneratorHarness.UsersPath}(1,10)-(1,19): The column 'node' has the type 'hierarchyid', "
                + "which SqlSource cannot give a C# type.  Reference the package Microsoft.SqlServer.Types and map "
                + "it with the type override, as hierarchyid=Microsoft.SqlServer.Types.SqlHierarchyId.",
        ]);
    }

    // A claim at Models reads no library's type, and SQL Server's spatial types have no other: the query gets
    // SQLSRC246 and no models, as without the library.
    [Fact]
    public void Run_ModelsClaimOfSqlServerSpatial_Reports246()
    {
        var run = RunPlaces(
            WithSqlServerBytes,
            GeneratorHarness.Json(
                new JsonObject
                {
                    ["output"] = "Models",
                    ["libraryTypes"] = new JsonObject { ["netTopologySuite"] = "on" },
                }
            )
        );

        run.CompilationErrors.ShouldBeEmpty();
        run.Diagnostics.ShouldBe([PlaceHasNoCSharpType]);
        ModelFiles(run).ShouldBeEmpty();
        QueryOf(run).Columns.ShouldNotBeNull().Select(column => column.Text).ShouldBe([Geometry, Geometry]);
    }

    // ListEvents of the file, or the query of the name, whose one column, at, is a timestamptz read from
    // public.events.at.
    private static SidecarEntry EventsEntry(SqlFile file, string name = "ListEvents") =>
        Entry(file, name, [], [Column("at", Timestamptz, origin: EventsAt)]);

    // ListShapes of the file, whose one column, shape, is PostGIS's geometry.
    private static SidecarEntry ShapesEntry(SqlFile file) =>
        Entry(file, "ListShapes", [], [Column("shape", PostgisGeometry)]);

    // A base type of PostGIS, in the schema.
    private static PostgresType Postgis(string schema, string internalName) =>
        TestSidecars.Postgres(name: internalName, schema: schema, internalName: internalName);

    // A CLR type of sys, as the tool describes one: its name, and its user type of the same name with its assembly.
    private static SqlServerType SqlServerClr(string name) =>
        TestSidecars.SqlServer(
            name,
            maxLength: -1,
            precision: 0,
            userType: new SqlServerUserType("sys", name, "Microsoft.SqlServer.Types, Version=11.0.0.0")
        );

    // ListPlaces under mssql, whose columns are place, a nullable geography, and shape, a geometry, with these
    // references and the project's settings.
    private static GeneratorRun RunPlaces(MetadataReference[] references, string? settings = null)
    {
        var file = new SqlFile(GeneratorHarness.UsersPath, ListPlaces);
        var entry = MethodRuns.SqlServerEntry(
            file,
            "ListPlaces",
            [],
            [
                TestSidecars.Column(0, "place", SqlServerClr("geography"), nullable: true),
                TestSidecars.Column(1, "shape", SqlServerClr("geometry"), nullable: false),
            ]
        );
        return MethodRuns.RunSqlServer(file, [entry], references: references, settings: settings);
    }

    // The settings of the library types that say this of NetTopologySuite.
    private static string NetTopologySuiteIs(string state) =>
        Settings("libraryTypes", new JsonObject { ["netTopologySuite"] = state });

    // The one query of the run's one file.
    private static QueryTypes QueryOf(GeneratorRun run) =>
        StepOutputs.Single<FileTypes>(run, TrackingNames.FileTypes).Queries.ShouldHaveSingleItem();

    // The settings of the library types that say this of NodaTime.
    private static string NodaTimeIs(string state) => Settings("libraryTypes", new JsonObject { ["nodaTime"] = state });

    // The settings of one key, a JSON object.
    private static string Settings(string key, JsonObject value) =>
        GeneratorHarness.Json(new JsonObject { [key] = value });

    // ListEvents of this text at Methods, with these references and the project's settings, and the folder's settings
    // file when it is given.
    private static GeneratorRun RunEvents(
        string text,
        MetadataReference[] references,
        string? settings = null,
        string? folderFile = null
    )
    {
        var file = new SqlFile(GeneratorHarness.UsersPath, text);
        return MethodRuns.Run(
            file,
            [EventsEntry(file)],
            references: references,
            settings: settings,
            otherFiles: folderFile is null ? null : [GeneratorHarness.SettingsFile(FolderSettingsPath, folderFile)]
        );
    }

    // ListDates of the file, whose one column, d, is a nullable date.
    private static SidecarEntry DatesEntry(SqlFile file) =>
        MethodRuns.SqlServerEntry(
            file,
            "ListDates",
            [],
            [TestSidecars.Column(0, "d", TestSidecars.SqlServer("date", 3), nullable: true)]
        );

    // ListDates of this text at Methods under mssql.
    private static GeneratorRun RunDates(string text, MetadataReference[] references)
    {
        var file = new SqlFile(GeneratorHarness.UsersPath, text);
        return MethodRuns.RunSqlServer(file, [DatesEntry(file)], references: references);
    }

    // ListOrders under mssql, whose one column, placed_at, is a datetime2, with NodaTime on in the project's settings
    // file.
    private static GeneratorRun RunOrders(MetadataReference[] references)
    {
        var file = new SqlFile(GeneratorHarness.UsersPath, "-- name: ListOrders\nSELECT placed_at FROM orders;\n");
        var entry = MethodRuns.SqlServerEntry(
            file,
            "ListOrders",
            [],
            [TestSidecars.Column(0, "placed_at", TestSidecars.SqlServer("datetime2", 8), nullable: false)]
        );
        return MethodRuns.RunSqlServer(file, [entry], references: references, settings: NodaTimeIs("on"));
    }
}
