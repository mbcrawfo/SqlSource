namespace SqlSource.Generation.Converters;

/// <summary>
/// One edge of a library's table of conversions: the method that converts its argument, named <c>value</c>, to its
/// return type.  Each type is written as C# writes the types of a converter, <c>ClrTypeName.KeywordTextOf</c>.  Its
/// method's name is the return type's own name, <c>From</c>, then the argument's, <c>String</c> for <c>string</c>.
/// </summary>
/// <param name="argument">The type the method takes.</param>
/// <param name="returnType">The type the method returns.</param>
/// <param name="body">The method's whole body over the argument: <c>=&gt;</c> and an expression with its <c>;</c>, or
/// a block.</param>
/// <param name="scope">The library the edge belongs to, and the engines and drivers it serves.</param>
/// <param name="returnsNull">Whether the method returns its type with <c>?</c>, which the edge's return type is
/// without.</param>
internal readonly struct ConversionEdge(
    string argument,
    string returnType,
    string body,
    LibraryScope scope,
    bool returnsNull = false
)
{
    private const string String = "string";

    /// <summary>The type the method takes.</summary>
    public string Argument { get; } = argument;

    /// <summary>The type the method returns.</summary>
    public string Return { get; } = returnType;

    /// <summary>The method's whole body.</summary>
    public string Body { get; } = body;

    /// <summary>The library the edge belongs to, and the engines and drivers it serves.</summary>
    public LibraryScope Scope { get; } = scope;

    /// <summary>Whether the method returns its type with <c>?</c>.</summary>
    public bool ReturnsNull { get; } = returnsNull;

    /// <summary>The method's name.</summary>
    public string Name => NameOf(Return) + "From" + NameOf(Argument);

    /// <summary>A type's own name, <c>string</c> for <c>string</c>.</summary>
    public static string ShortNameOf(string type) => type.Substring(type.LastIndexOf('.') + 1);

    private static string NameOf(string type) => type == String ? "String" : ShortNameOf(type);
}
