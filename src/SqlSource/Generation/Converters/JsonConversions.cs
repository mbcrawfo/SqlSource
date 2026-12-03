using SqlSource.Generation.Emitting;
using SqlSource.Settings.Libraries;

namespace SqlSource.Generation.Converters;

/// <summary>
/// System.Text.Json's conversions: the edges that join its types to the <c>string</c> a driver reads and writes JSON
/// as, and the text of the class the generator emits to hold their methods.  One table drives both, so a converter
/// never names a method the class lacks.  It names System.Text.Json's types only as text.
/// </summary>
internal static class JsonConversions
{
    /// <summary>The class's name, as a converter's method is written.</summary>
    public const string ClassName = "global::SqlSource.JsonConversions";

    private const string ShortClassName = "JsonConversions";

    // As ClrTypeName.KeywordTextOf writes the type of a converter.
    private const string String = "string";

    private const string Parse = "global::System.Text.Json.Nodes.JsonNode.Parse(value)";

    private const string BodyIndent = GeneratedText.Indent + GeneratedText.Indent + GeneratedText.Indent;

    // Npgsql 10 reads and writes the nodes itself, and every version of Npgsql the element and the document.
    private static readonly LibraryScope SqlServerOnly = new(SqlLibrary.Json, ConverterTargets.SqlServer);

    private static readonly LibraryScope NodeTargets = new(
        SqlLibrary.Json,
        ConverterTargets.SqlServer | ConverterTargets.NpgsqlBefore10
    );

    // Every edge, in the order the class declares its methods.  A node's parse gives null for a JSON null, so its read
    // returns its type with ?, and a cast to the object or the array throws InvalidCastException for a value of another
    // kind.
    private static readonly ConversionEdge[] Table =
    [
        new(
            String,
            JsonTypes.Element,
            "{\n"
                + BodyIndent
                + "using var document = global::System.Text.Json.JsonDocument.Parse(value);\n"
                + BodyIndent
                + "return document.RootElement.Clone();\n"
                + GeneratedText.Indent
                + GeneratedText.Indent
                + "}",
            SqlServerOnly
        ),
        new(JsonTypes.Element, String, "=> value.GetRawText();", SqlServerOnly),
        new(String, JsonTypes.Document, "=> global::System.Text.Json.JsonDocument.Parse(value);", SqlServerOnly),
        new(JsonTypes.Document, String, "=> value.RootElement.GetRawText();", SqlServerOnly),
        new(String, JsonTypes.Node, "=> " + Parse + ";", NodeTargets, returnsNull: true),
        new(JsonTypes.Node, String, "=> value.ToJsonString();", NodeTargets),
        new(String, JsonTypes.Object, "=> (" + JsonTypes.Object + "?)" + Parse + ";", NodeTargets, returnsNull: true),
        new(JsonTypes.Object, String, "=> value.ToJsonString();", NodeTargets),
        new(String, JsonTypes.Array, "=> (" + JsonTypes.Array + "?)" + Parse + ";", NodeTargets, returnsNull: true),
        new(JsonTypes.Array, String, "=> value.ToJsonString();", NodeTargets),
    ];

    /// <summary>The ten edges, in the order of <see cref="ConverterSet.Comparer" />.</summary>
    public static EquatableArray<Converter> Edges { get; } =
        ConversionClass.EdgesOf(ClassName, ShortClassName, Table, IsValueType);

    /// <summary>
    /// The whole file of the class: the header every generated file has, then <c>internal static class
    /// JsonConversions</c>, marked embedded, in the namespace <c>SqlSource</c> with one method for each edge.  It has
    /// <c>\n</c> line endings and compiles without a warning on .NET 8 and later.
    /// </summary>
    public static string Source { get; } = ConversionClass.SourceOf(ShortClassName, Table);

    // Of the types of the table, only the element is a value type.
    private static bool IsValueType(string type) => type == JsonTypes.Element;
}
