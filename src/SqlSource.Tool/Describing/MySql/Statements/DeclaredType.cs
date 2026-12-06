using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SqlSource.Snapshot;
using SqlSource.Tool.Describing.MySql.Types;

namespace SqlSource.Tool.Describing.MySql.Statements;

/// <summary>
/// Reads the type a user declares for a parameter.  A declaration is never sent to the server, so this reader is all
/// that checks it.
/// </summary>
/// <remarks>
/// The grammar, in any case, with any white space between words and around the parentheses: <c>tinyint</c>,
/// <c>smallint</c>, <c>mediumint</c>, <c>int</c>, <c>integer</c> (written <c>int</c>) and <c>bigint</c>, each with an
/// optional <c>unsigned</c>; <c>char(n)</c> with <c>n</c> from 1 to 255; <c>varchar(n)</c> with <c>n</c> from 1 to
/// 16383; and <c>text</c>.  <c>n</c> is ASCII digits only.  Nothing else is read: no <c>signed</c>, no display width
/// and no bare <c>char</c>.
/// </remarks>
internal static class DeclaredType
{
    /// <summary>Why a declaration was not read.</summary>
    public const string NotRead = "it is not a type the describer reads";

    private const int MaxChar = 255;
    private const int MaxVarchar = 16383;

    /// <summary>The type the text declares, or null for a text outside the grammar.</summary>
    public static MySqlType? Read(string text)
    {
        var tokens = Tokenize(text);
        if (tokens is null || tokens.Count == 0)
        {
            return null;
        }

        return tokens[0].ToUpperInvariant() switch
        {
            "TINYINT" => ReadInteger("tinyint", tokens),
            "SMALLINT" => ReadInteger("smallint", tokens),
            "MEDIUMINT" => ReadInteger("mediumint", tokens),
            "INT" or "INTEGER" => ReadInteger("int", tokens),
            "BIGINT" => ReadInteger("bigint", tokens),
            "TEXT" when tokens.Count == 1 => MySqlFamilyTypes.Of("text", false, null),
            "CHAR" => ReadCharacters("char", MaxChar, tokens),
            "VARCHAR" => ReadCharacters("varchar", MaxVarchar, tokens),
            _ => null,
        };
    }

    private static MySqlType? ReadInteger(string dataType, List<string> tokens) =>
        tokens.Count switch
        {
            1 => MySqlFamilyTypes.Of(dataType, false, null),
            2 when tokens[1].Equals("unsigned", System.StringComparison.OrdinalIgnoreCase) => MySqlFamilyTypes.Of(
                dataType,
                true,
                null
            ),
            _ => null,
        };

    private static MySqlType? ReadCharacters(string dataType, int max, List<string> tokens) =>
        tokens is [_, "(", var digits, ")"]
        && IsAsciiDigits(digits)
        && int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var length)
        && length is >= 1
        && length <= max
            ? MySqlFamilyTypes.Of(dataType, false, length)
            : null;

    private static bool IsAsciiDigits(string text) => text.Length > 0 && text.All(char.IsAsciiDigit);

    // The words (ASCII letters and digits) and the two parentheses of the text, or null for any other character that
    // is not white space.
    private static List<string>? Tokenize(string text)
    {
        var tokens = new List<string>();
        var start = -1;
        for (var index = 0; index <= text.Length; index++)
        {
            var character = index < text.Length ? text[index] : ' ';
            var isWord = character is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9');
            if (isWord)
            {
                if (start < 0)
                {
                    start = index;
                }

                continue;
            }

            if (start >= 0)
            {
                tokens.Add(text[start..index]);
                start = -1;
            }

            if (character is '(' or ')')
            {
                tokens.Add(character.ToString());
            }
            else if (!char.IsWhiteSpace(character))
            {
                return null;
            }
        }

        return tokens;
    }
}
