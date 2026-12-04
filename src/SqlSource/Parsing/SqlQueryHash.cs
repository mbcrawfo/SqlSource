using System;
using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;
using SqlSource.Parsing.Tokens;

namespace SqlSource.Parsing;

/// <summary>
/// The hash that ties a query to a description of it.
/// </summary>
/// <remarks>
/// SHA-256, in lower-case hex, of the UTF-8 bytes of: the file's dialect choice, as
/// <see cref="SqlDialectName.Format" /> writes it, which is the canonical name alone for a dialect with no options
/// and no server version, so that no such dialect hashes differently from before they were part of it; a line feed;
/// the query's SQL without comments, with each use of a list as the SQL writes it and each token as
/// <c>{{name:default}}</c>, <c>{{name:}}</c> for an empty default and <c>{{name}}</c> for none; a line feed; and for
/// each parameter that a <c>-- param:</c> marker declares with a type, a nullability or both, in the order of the
/// query's list, its name, a space and its type when it has one, <c> null</c> or <c> not null</c> when the marker says
/// so, and a line feed; then, only for a query whose
/// <c>-- variable:</c> markers name any, for each name once, in marker order and as first written, <c>@</c>, the name
/// and a line feed, so that no other query's hash moved when the marker came.  A comment changes no type and is not
/// part of it, nor is a marker that gives neither, which describes nothing; a parameter's name, a default, a declared
/// type or nullability and a marked variable, which takes a name out of the parameters, are.  The definition is a
/// contract with the files that hold a hash: changing it makes every one of them stale.
/// </remarks>
internal static class SqlQueryHash
{
    private const string Hex = "0123456789abcdef";

    /// <summary>
    /// Computes the hash.  <paramref name="segments" /> is the comment-stripped SQL.  Nothing calls this while a
    /// file is parsed: a query that needs no description never pays for it.
    /// </summary>
    public static string Compute(
        SqlDialectChoice dialectChoice,
        EquatableArray<SqlSegment> segments,
        EquatableArray<SqlToken> tokens,
        EquatableArray<SqlQueryParameter> parameters,
        EquatableArray<string> markedVariables
    )
    {
        var input = new StringBuilder();
        _ = input.Append(SqlDialectName.Format(dialectChoice)).Append('\n');
        foreach (var segment in segments)
        {
            switch (segment.Kind)
            {
                // A list's use is hashed as the text it is, so a list changes nothing that the hash reads.
                case SqlSegmentKind.Literal:
                case SqlSegmentKind.List:
                case SqlSegmentKind.ListNullTest:
                    _ = input.Append(segment.Text);
                    break;
                case SqlSegmentKind.Token:
                    _ = input.Append("{{").Append(segment.Text);
                    if (DefaultOf(tokens, segment.Text) is { } defaultText)
                    {
                        _ = input.Append(':').Append(defaultText);
                    }

                    _ = input.Append("}}");
                    break;
                default:
                    throw UnexpectedEnumValueException.Of(segment.Kind);
            }
        }

        _ = input.Append('\n');
        foreach (var parameter in parameters)
        {
            if (!parameter.IsDeclared || (parameter.Type is null && parameter.Nullable is null))
            {
                continue;
            }

            _ = input.Append(parameter.Name);
            if (parameter.Type is not null)
            {
                _ = input.Append(' ').Append(parameter.Type);
            }

            if (parameter.Nullable is { } nullable)
            {
                _ = input.Append(nullable ? " null" : " not null");
            }

            _ = input.Append('\n');
        }

        // A parameter's line starts with its name, which holds no @ at its start, so a variable's line is never one.
        foreach (var variable in markedVariables)
        {
            _ = input.Append('@').Append(variable).Append('\n');
        }

        using var sha = SHA256.Create();
        var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(input.ToString()));
        var hex = new char[hash.Length * 2];
        for (var index = 0; index < hash.Length; index++)
        {
            hex[index * 2] = Hex[hash[index] >> 4];
            hex[(index * 2) + 1] = Hex[hash[index] & 0xF];
        }

        return new string(hex);
    }

    /// <summary>Refuses a bare dialect, which would hash a file without its options.  No call of it compiles.</summary>
#pragma warning disable S1133 // It is kept for good: it is what makes a bare dialect fail to compile.
    [Obsolete(SqlDialectChoice.BareDialectRefused, error: true)]
#pragma warning restore S1133
    [ExcludeFromCodeCoverage]
    public static string Compute(
        SqlDialect dialect,
        EquatableArray<SqlSegment> segments,
        EquatableArray<SqlToken> tokens,
        EquatableArray<SqlQueryParameter> parameters,
        EquatableArray<string> markedVariables
    ) => throw new NotSupportedException(SqlDialectChoice.BareDialectRefused);

    private static string? DefaultOf(EquatableArray<SqlToken> tokens, string name)
    {
        foreach (var token in tokens)
        {
            if (token.Name == name)
            {
                return token.Default;
            }
        }

        return null;
    }
}
