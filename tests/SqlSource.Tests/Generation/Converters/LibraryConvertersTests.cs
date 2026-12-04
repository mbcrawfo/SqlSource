using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Shouldly;
using SqlSource.Generation.Converters;
using SqlSource.Generation.Types.Drivers;
using SqlSource.Settings.Libraries;
using SqlSource.Testing.Generator;
using Xunit;

namespace SqlSource.Tests.Generation.Converters;

public sealed class LibraryConvertersTests
{
    private const string ClassName = "global::SqlSource.NodaTimeConversions";

    private const string DateTime = "global::System.DateTime";

    private const string DateTimeOffset = "global::System.DateTimeOffset";

    private const string TimeSpan = "global::System.TimeSpan";

    // Every edge of NodaTime's SQL Server conversions: its argument, its return type and the method's name.
    private static readonly (string Argument, string Return, string Name)[] Edges =
    [
        (DateTime, "global::NodaTime.LocalDate", "LocalDateFromDateTime"),
        ("global::NodaTime.LocalDate", DateTime, "DateTimeFromLocalDate"),
        (TimeSpan, "global::NodaTime.LocalTime", "LocalTimeFromTimeSpan"),
        ("global::NodaTime.LocalTime", TimeSpan, "TimeSpanFromLocalTime"),
        (DateTime, "global::NodaTime.LocalDateTime", "LocalDateTimeFromDateTime"),
        ("global::NodaTime.LocalDateTime", DateTime, "DateTimeFromLocalDateTime"),
        (DateTimeOffset, "global::NodaTime.OffsetDateTime", "OffsetDateTimeFromDateTimeOffset"),
        ("global::NodaTime.OffsetDateTime", DateTimeOffset, "DateTimeOffsetFromOffsetDateTime"),
        (DateTime, "global::NodaTime.Instant", "InstantFromDateTime"),
        ("global::NodaTime.Instant", DateTime, "DateTimeFromInstant"),
        (DateTimeOffset, "global::NodaTime.Instant", "InstantFromDateTimeOffset"),
        ("global::NodaTime.Instant", DateTimeOffset, "DateTimeOffsetFromInstant"),
        (TimeSpan, "global::NodaTime.Duration", "DurationFromTimeSpan"),
        ("global::NodaTime.Duration", TimeSpan, "TimeSpanFromDuration"),
    ];

    private const string JsonClassName = "global::SqlSource.JsonConversions";

    // Every edge of System.Text.Json's conversions: its argument, its return type, the method's name and the targets it
    // serves.
    private static readonly (string Argument, string Return, string Name, ConverterTargets Targets)[] JsonEdges =
    [
        ("string", JsonTypes.Element, "JsonElementFromString", ConverterTargets.SqlServer),
        (JsonTypes.Element, "string", "StringFromJsonElement", ConverterTargets.SqlServer),
        ("string", JsonTypes.Document, "JsonDocumentFromString", ConverterTargets.SqlServer),
        (JsonTypes.Document, "string", "StringFromJsonDocument", ConverterTargets.SqlServer),
        ("string", JsonTypes.Node, "JsonNodeFromString", NodeTargets),
        (JsonTypes.Node, "string", "StringFromJsonNode", NodeTargets),
        ("string", JsonTypes.Object, "JsonObjectFromString", NodeTargets),
        (JsonTypes.Object, "string", "StringFromJsonObject", NodeTargets),
        ("string", JsonTypes.Array, "JsonArrayFromString", NodeTargets),
        (JsonTypes.Array, "string", "StringFromJsonArray", NodeTargets),
    ];

    private const ConverterTargets NodeTargets = ConverterTargets.SqlServer | ConverterTargets.NpgsqlBefore10;

    [Fact]
    public void Of_WithoutNodaTime_IsEmpty() =>
        LibraryConverters
            .Of(new LibraryProbe(NodaTime: false, NpgsqlNodaTime: true, NodaTimeVersion: null))
            .ShouldBe(EquatableArray<Converter>.Empty);

    [Fact]
    public void Of_WithNodaTime_HasTheFourteenEdges()
    {
        var edges = LibraryConverters.Of(Probe());

        edges
            .Select(edge => (edge.ArgumentText, edge.ReturnText, edge.Method))
            .ShouldBe(
                Edges
                    .Select(edge => (edge.Argument, edge.Return, ClassName + "." + edge.Name))
                    .OrderBy(edge => edge.Argument, System.StringComparer.Ordinal)
                    .ThenBy(edge => edge.Return, System.StringComparer.Ordinal)
            );
        edges.Count.ShouldBe(14);
    }

    [Fact]
    public void Of_EveryEdge_IsALibraryEdgeWithoutAFaultOrALocation()
    {
        foreach (var edge in LibraryConverters.Of(Probe()))
        {
            edge.Origin.ShouldBe(ConverterOrigin.Library);
            edge.Fault.ShouldBeNull();
            edge.Location.ShouldBeNull();
            edge.WarningIds.ShouldBeEmpty();
            edge.ArgumentIsValueType.ShouldBeTrue();
            edge.ReturnIsValueType.ShouldBeTrue();
            edge.Library.ShouldBe(new LibraryScope(SqlLibrary.NodaTime, ConverterTargets.SqlServer));
        }
    }

    [Fact]
    public void Of_EveryEdge_IsNamedByItsMethodAndItsArgument()
    {
        var edges = LibraryConverters.Of(Probe()).ToDictionary(edge => edge.Method);

        edges[ClassName + ".LocalDateFromDateTime"]
            .DisplayName.ShouldBe("SqlSource.NodaTimeConversions.LocalDateFromDateTime(DateTime)");
        edges[ClassName + ".DateTimeOffsetFromInstant"]
            .DisplayName.ShouldBe("SqlSource.NodaTimeConversions.DateTimeOffsetFromInstant(Instant)");
    }

    [Fact]
    public void Of_TwiceOverEqualProbes_IsEqual()
    {
        var first = LibraryConverters.Of(Probe() with { Json = true });
        var second = LibraryConverters.Of(Probe() with { Json = true });

        // Calls Equals, since ShouldBe compares the two item by item and never reaches the array's equality.
        first.Equals(second).ShouldBeTrue();
    }

    [Fact]
    public void SourceOf_NodaTime_IsTheClassOfTheEdgesWithTheStandardHeader()
    {
        var source = LibraryConverters.SourceOf(SqlLibrary.NodaTime).ShouldNotBeNull();

        source.ShouldBe(NodaTimeConversions.Source);
        source.ShouldStartWith("// <auto-generated/>\n#nullable enable\n");
        source.ShouldNotContain("\r");
        source.ShouldContain("namespace SqlSource");
        source.ShouldContain(
            "    [global::Microsoft.CodeAnalysis.Embedded]\n    internal static class NodaTimeConversions\n"
        );
    }

    [Fact]
    public void HintNameOf_NodaTime_IsAFileNoTypeOrModelCanHave()
    {
        var name = LibraryConverters.HintNameOf(SqlLibrary.NodaTime);

        name.ShouldBe("SqlSource-NodaTimeConversions.g.cs");
        name.ShouldNotEndWith("-Model.g.cs");
        name.ShouldNotEndWith("-Methods.g.cs");
    }

    [Theory]
    [InlineData("3.1.9")]
    [InlineData("3.3.7")]
    public void SourceOf_NodaTime_CompilesWithoutWarnings(string version)
    {
        var compilation = GeneratorHarness.CreateCompilation(
            [
                new SourceFile("/app/NodaTimeConversions.g.cs", NodaTimeConversions.Source),
                new SourceFile("/app/EmbeddedAttribute.g.cs", GeneratedFile.EmbeddedAttribute),
            ],
            references: [LibraryReferences.NodaTime(version)]
        );
        compilation = compilation.WithOptions(
            compilation
                .Options.WithGeneralDiagnosticOption(ReportDiagnostic.Error)
                .WithNullableContextOptions(NullableContextOptions.Enable)
        );

        compilation
            .GetDiagnostics(TestContext.Current.CancellationToken)
            .Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning)
            .Select(diagnostic => diagnostic.ToString())
            .ShouldBeEmpty();
    }

    [Fact]
    public void SourceOf_EveryEdge_DeclaresItsMethod()
    {
        var tree = CSharpSyntaxTree.ParseText(
            NodaTimeConversions.Source,
            cancellationToken: TestContext.Current.CancellationToken
        );
        var declared = tree.GetRoot(TestContext.Current.CancellationToken)
            .DescendantNodes()
            .OfType<Microsoft.CodeAnalysis.CSharp.Syntax.MethodDeclarationSyntax>()
            .Select(method => method.Identifier.ValueText)
            .ToArray();

        foreach (var edge in LibraryConverters.Of(Probe()))
        {
            declared.ShouldContain(edge.Method[(ClassName.Length + 1)..]);
        }

        declared.Length.ShouldBe(14);
    }

    [Fact]
    public void Of_WithJson_HasTheTenEdges()
    {
        var edges = LibraryConverters.Of(JsonProbe());

        edges
            .Select(edge => (edge.ArgumentText, edge.ReturnText, edge.Method, edge.Library!.Targets))
            .ShouldBe(
                JsonEdges
                    .Select(edge => (edge.Argument, edge.Return, JsonClassName + "." + edge.Name, edge.Targets))
                    .OrderBy(edge => edge.Argument, System.StringComparer.Ordinal)
                    .ThenBy(edge => edge.Return, System.StringComparer.Ordinal)
            );
        edges.ShouldBe(JsonConversions.Edges);
    }

    [Fact]
    public void Of_WithJson_EveryEdgeIsALibraryEdgeOfJson()
    {
        foreach (var edge in LibraryConverters.Of(JsonProbe()))
        {
            edge.Origin.ShouldBe(ConverterOrigin.Library);
            edge.Fault.ShouldBeNull();
            edge.Location.ShouldBeNull();
            edge.WarningIds.ShouldBeEmpty();
            edge.ArgumentIsValueType.ShouldBe(edge.ArgumentText == JsonTypes.Element);
            edge.ReturnIsValueType.ShouldBe(edge.ReturnText == JsonTypes.Element);
            edge.Library.ShouldNotBeNull().Library.ShouldBe(SqlLibrary.Json);
            edge.Serves(ConverterTargets.SqlServer).ShouldBeTrue();
            edge.Serves(ConverterTargets.Npgsql10).ShouldBeFalse();
            edge.Serves(ConverterTargets.NpgsqlBefore10)
                .ShouldBe(JsonTypes.IsNode(edge.ArgumentText) || JsonTypes.IsNode(edge.ReturnText));
        }
    }

    [Fact]
    public void Of_WithJson_IsNamedByItsMethodAndItsArgument()
    {
        var edges = LibraryConverters.Of(JsonProbe()).ToDictionary(edge => edge.Method);

        edges[JsonClassName + ".JsonElementFromString"]
            .DisplayName.ShouldBe("SqlSource.JsonConversions.JsonElementFromString(string)");
        edges[JsonClassName + ".StringFromJsonObject"]
            .DisplayName.ShouldBe("SqlSource.JsonConversions.StringFromJsonObject(JsonObject)");
    }

    [Fact]
    public void Of_WithNodaTimeAndJson_IsBothSortedAsTheSetSortsThem()
    {
        var edges = LibraryConverters.Of(Probe() with { Json = true });

        edges.Count.ShouldBe(24);
        edges.ShouldBe(
            NodaTimeConversions.Edges.Concat(JsonConversions.Edges).OrderBy(edge => edge, ConverterSet.Comparer)
        );
    }

    // Units 3-6 and 3-7 decide what MySqlConnector reads of the libraries: until then no edge serves it.
    [Fact]
    public void Of_WithNodaTimeAndJson_ServesNoMySqlConnector() =>
        LibraryConverters
            .Of(Probe() with { Json = true })
            .ShouldAllBe(edge => !edge.Serves(ConverterTargets.MySqlConnector));

    [Fact]
    public void SourceOf_Json_IsTheClassOfTheEdgesWithTheStandardHeader()
    {
        var source = LibraryConverters.SourceOf(SqlLibrary.Json).ShouldNotBeNull();

        source.ShouldBe(JsonConversions.Source);
        source.ShouldStartWith("// <auto-generated/>\n#nullable enable\n");
        source.ShouldNotContain("\r");
        source.ShouldContain(
            "namespace SqlSource\n{\n    [global::Microsoft.CodeAnalysis.Embedded]\n"
                + "    internal static class JsonConversions\n"
        );
        source.ShouldContain(
            "        internal static global::System.Text.Json.JsonElement JsonElementFromString(string value)\n"
                + "        {\n"
                + "            using var document = global::System.Text.Json.JsonDocument.Parse(value);\n"
                + "            return document.RootElement.Clone();\n"
                + "        }\n"
        );
        source.ShouldContain(
            "        internal static global::System.Text.Json.Nodes.JsonObject? JsonObjectFromString(string value) => "
                + "(global::System.Text.Json.Nodes.JsonObject?)global::System.Text.Json.Nodes.JsonNode.Parse(value);\n"
        );
        source.ShouldContain(
            "        internal static string StringFromJsonDocument(global::System.Text.Json.JsonDocument value) => "
                + "value.RootElement.GetRawText();\n"
        );
    }

    [Fact]
    public void HintNameOf_Json_IsTheFileOfItsClass() =>
        LibraryConverters.HintNameOf(SqlLibrary.Json).ShouldBe("SqlSource-JsonConversions.g.cs");

    // On the runtime's System.Text.Json and on .NET 8's.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SourceOf_Json_CompilesWithoutWarnings(bool net8)
    {
        var compilation = GeneratorHarness.CreateCompilation(
            [
                new SourceFile("/app/JsonConversions.g.cs", JsonConversions.Source),
                new SourceFile("/app/EmbeddedAttribute.g.cs", GeneratedFile.EmbeddedAttribute),
            ],
            supportedFramework: !net8,
            references: net8 ? LibraryReferences.Net8Framework : []
        );
        compilation = compilation.WithOptions(
            compilation
                .Options.WithGeneralDiagnosticOption(ReportDiagnostic.Error)
                .WithNullableContextOptions(NullableContextOptions.Enable)
        );

        compilation
            .GetDiagnostics(TestContext.Current.CancellationToken)
            .Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning)
            .Select(diagnostic => diagnostic.ToString())
            .ShouldBeEmpty();
    }

    [Fact]
    public void SourceOf_EveryJsonEdge_DeclaresItsMethod()
    {
        var declared = CSharpSyntaxTree
            .ParseText(JsonConversions.Source, cancellationToken: TestContext.Current.CancellationToken)
            .GetRoot(TestContext.Current.CancellationToken)
            .DescendantNodes()
            .OfType<Microsoft.CodeAnalysis.CSharp.Syntax.MethodDeclarationSyntax>()
            .Select(method => method.Identifier.ValueText)
            .ToArray();

        declared.ShouldBe(
            JsonConversions.Edges.Select(edge => edge.Method[(JsonClassName.Length + 1)..]),
            ignoreOrder: true
        );
    }

    // NetTopologySuite's class holds the four shared instances of the spatial read path and nothing else, and makes
    // them at its first use.
    [Fact]
    public void SourceOf_NetTopologySuite_IsTheClassOfTheFourInstances()
    {
        const string Reader = "global::NetTopologySuite.IO.SqlServerBytesReader";
        const string Writer = "global::NetTopologySuite.IO.SqlServerBytesWriter";
        const string Field = "internal static readonly";

        var source = LibraryConverters.SourceOf(SqlLibrary.NetTopologySuite).ShouldNotBeNull();

        source.ShouldBe(NetTopologySuiteConversions.Source);

        var container = CSharpSyntaxTree
            .ParseText(source, cancellationToken: TestContext.Current.CancellationToken)
            .GetCompilationUnitRoot(TestContext.Current.CancellationToken)
            .Members.ShouldHaveSingleItem()
            .ShouldBeAssignableTo<Microsoft.CodeAnalysis.CSharp.Syntax.BaseNamespaceDeclarationSyntax>()
            .ShouldNotBeNull();
        container.Name.ToString().ShouldBe("SqlSource");

        var declaration = container
            .Members.ShouldHaveSingleItem()
            .ShouldBeOfType<Microsoft.CodeAnalysis.CSharp.Syntax.ClassDeclarationSyntax>();
        declaration.Identifier.ValueText.ShouldBe("NetTopologySuiteConversions");
        WordsOf(declaration.Modifiers).ShouldBe("internal static");

        declaration
            .Members.OfType<Microsoft.CodeAnalysis.CSharp.Syntax.FieldDeclarationSyntax>()
            .Select(field =>
            {
                var variable = field.Declaration.Variables.ShouldHaveSingleItem();

                return (
                    WordsOf(field.Modifiers),
                    field.Declaration.Type.ToString(),
                    variable.Identifier.ValueText,
                    variable.Initializer.ShouldNotBeNull().Value.NormalizeWhitespace().ToString()
                );
            })
            .ShouldBe(
                [
                    (Field, Reader, "GeographyReader", Normalized($"new {Reader} {{ IsGeography = true }}")),
                    (Field, Writer, "GeographyWriter", Normalized($"new {Writer} {{ IsGeography = true }}")),
                    (Field, Reader, "GeometryReader", Normalized($"new {Reader}()")),
                    (Field, Writer, "GeometryWriter", Normalized($"new {Writer}()")),
                ],
                ignoreOrder: true
            );

        var constructor = declaration
            .Members.OfType<Microsoft.CodeAnalysis.CSharp.Syntax.ConstructorDeclarationSyntax>()
            .ShouldHaveSingleItem();
        WordsOf(constructor.Modifiers).ShouldBe("static");
        constructor.Body.ShouldNotBeNull().Statements.ShouldBeEmpty();

        declaration.Members.Count.ShouldBe(5);

        static string WordsOf(SyntaxTokenList modifiers) =>
            string.Join(' ', modifiers.Select(modifier => modifier.ValueText));

        static string Normalized(string expression) =>
            SyntaxFactory.ParseExpression(expression).NormalizeWhitespace().ToString();
    }

    [Fact]
    public void HintNameOf_NetTopologySuite_IsAFileNoTypeOrModelCanHave() =>
        LibraryConverters
            .HintNameOf(SqlLibrary.NetTopologySuite)
            .ShouldBe("SqlSource-NetTopologySuiteConversions.g.cs");

    // NetTopologySuite has no edges: the spatial read path is no converter.
    [Fact]
    public void Of_WithNetTopologySuite_IsEmpty() =>
        LibraryConverters
            .Of(
                new LibraryProbe(
                    NodaTime: false,
                    NpgsqlNodaTime: false,
                    NodaTimeVersion: null,
                    NetTopologySuite: true,
                    NetTopologySuiteAtFloor: true,
                    SqlServerBytes: true
                )
            )
            .ShouldBe(EquatableArray<Converter>.Empty);

    [Theory]
    [InlineData("2.5.0")]
    [InlineData("2.6.0")]
    public void SourceOf_NetTopologySuite_CompilesWithoutWarnings(string version)
    {
        var compilation = GeneratorHarness.CreateCompilation(
            [
                new SourceFile("/app/NetTopologySuiteConversions.g.cs", NetTopologySuiteConversions.Source),
                new SourceFile("/app/EmbeddedAttribute.g.cs", GeneratedFile.EmbeddedAttribute),
            ],
            references: [LibraryReferences.NetTopologySuite(version), LibraryReferences.SqlServerBytes("2.1.0")]
        );
        compilation = compilation.WithOptions(
            compilation
                .Options.WithGeneralDiagnosticOption(ReportDiagnostic.Error)
                .WithNullableContextOptions(NullableContextOptions.Enable)
        );

        compilation
            .GetDiagnostics(TestContext.Current.CancellationToken)
            .Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning)
            .Select(diagnostic => diagnostic.ToString())
            .ShouldBeEmpty();
    }

    // A project that sees the internals of another one whose methods call a library's class too does not see the
    // other's: each class that a source declares is marked embedded.
    [Fact]
    public void SourceOf_EveryClass_IsEmbedded()
    {
        var classes = System
            .Enum.GetValues<SqlLibrary>()
            .Select(LibraryConverters.SourceOf)
            .OfType<string>()
            .SelectMany(source =>
                CSharpSyntaxTree
                    .ParseText(source, cancellationToken: TestContext.Current.CancellationToken)
                    .GetRoot(TestContext.Current.CancellationToken)
                    .DescendantNodes()
                    .OfType<Microsoft.CodeAnalysis.CSharp.Syntax.ClassDeclarationSyntax>()
            )
            .ToList();

        classes.Count.ShouldBe(3);
        classes.ShouldAllBe(declaration =>
            declaration
                .AttributeLists.SelectMany(list => list.Attributes)
                .Any(attribute => attribute.Name.ToString() == "global::Microsoft.CodeAnalysis.Embedded")
        );
    }

    private static LibraryProbe Probe() => new(NodaTime: true, NpgsqlNodaTime: false, NodaTimeVersion: null);

    private static LibraryProbe JsonProbe() =>
        new(NodaTime: false, NpgsqlNodaTime: false, NodaTimeVersion: null, Json: true);
}
