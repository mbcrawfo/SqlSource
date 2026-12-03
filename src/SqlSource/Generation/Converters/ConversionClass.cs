using System;
using System.Collections.Immutable;
using System.Text;
using SqlSource.Generation.Emitting;

namespace SqlSource.Generation.Converters;

/// <summary>
/// What every library's class of conversions shares: its namespace, the opening and closing of its file, and, for a
/// library with edges, its converters and its methods, both from its one table.
/// </summary>
internal static class ConversionClass
{
    /// <summary>The namespace of every library's class.</summary>
    public const string Namespace = "SqlSource";

    /// <summary>
    /// The converters of <paramref name="table" />, in the order of <see cref="ConverterSet.Comparer" />, each naming
    /// its method of <paramref name="className" />, which is <paramref name="shortClassName" /> written from
    /// <c>global::</c>.
    /// </summary>
    /// <param name="className">The class's name, as a converter's method is written.</param>
    /// <param name="shortClassName">The class's own name.</param>
    /// <param name="table">The class's edges.</param>
    /// <param name="isValueType">Whether a type of the table is a value type.</param>
    public static EquatableArray<Converter> EdgesOf(
        string className,
        string shortClassName,
        ConversionEdge[] table,
        Func<string, bool> isValueType
    )
    {
        var edges = ImmutableArray.CreateBuilder<Converter>(table.Length);
        foreach (var edge in table)
        {
            edges.Add(
                new Converter(
                    className + "." + edge.Name,
                    Namespace
                        + "."
                        + shortClassName
                        + "."
                        + edge.Name
                        + "("
                        + ConversionEdge.ShortNameOf(edge.Argument)
                        + ")",
                    edge.Argument,
                    isValueType(edge.Argument),
                    edge.Return,
                    isValueType(edge.Return),
                    EquatableArray<string>.Empty,
                    Fault: null,
                    ConverterOrigin.Library,
                    Location: null,
                    edge.Scope
                )
            );
        }

        edges.Sort(ConverterSet.Comparer);
        return new EquatableArray<Converter>(edges.ToImmutable());
    }

    /// <summary>
    /// The whole file of the class named <paramref name="shortClassName" />, with one method for each edge of
    /// <paramref name="table" />, in its order, an empty line between two.
    /// </summary>
    public static string SourceOf(string shortClassName, ConversionEdge[] table)
    {
        var builder = Open(shortClassName);
        for (var index = 0; index < table.Length; index++)
        {
            var edge = table[index];
            if (index > 0)
            {
                _ = builder.Append('\n');
            }

            _ = builder
                .Append(GeneratedText.Indent)
                .Append(GeneratedText.Indent)
                .Append("internal static ")
                .Append(edge.Return)
                .Append(edge.ReturnsNull ? "? " : " ")
                .Append(edge.Name)
                .Append('(')
                .Append(edge.Argument)
                .Append(" value)");
            _ =
                edge.Body[0] == '{'
                    ? builder.Append('\n').Append(GeneratedText.Indent).Append(GeneratedText.Indent)
                    : builder.Append(' ');
            _ = builder.Append(edge.Body).Append('\n');
        }

        return Close(builder);
    }

    /// <summary>
    /// A builder that holds the opening of the file of the class named <paramref name="shortClassName" />: the header
    /// every generated file has, the namespace, and the class, declared with
    /// <see cref="LibraryConverters.ClassDeclaration" />, up to its <c>{</c> and the line's end.
    /// </summary>
    public static StringBuilder Open(string shortClassName)
    {
        var builder = new StringBuilder(GeneratedText.Header);
        _ = builder.Append("\nnamespace ").Append(Namespace).Append("\n{\n");
        _ = builder.Append(LibraryConverters.ClassDeclaration).Append(shortClassName).Append('\n');
        return builder.Append(GeneratedText.Indent).Append("{\n");
    }

    /// <summary>Closes the class and the namespace that <see cref="Open" /> began, and gives the file's text.</summary>
    public static string Close(StringBuilder builder) =>
        builder.Append(GeneratedText.Indent).Append("}\n}\n").ToString();
}
