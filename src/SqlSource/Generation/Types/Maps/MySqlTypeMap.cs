using System;
using System.Collections.Generic;
using SqlSource.Settings;
using SqlSource.Snapshot;

namespace SqlSource.Generation.Types.Maps;

/// <summary>The type override's answer for the MySQL or MariaDB type of <paramref name="key" />, or null.</summary>
internal delegate TypeMapping? MySqlOverrideOf(string key);

/// <summary>
/// The base map of the MySQL and MariaDB family: the C# type of each type it has a row for.  The same rows serve
/// both engines.
/// </summary>
internal static class MySqlTypeMap
{
    private const string StringKeyword = "string";
    private const string Guid = "global::System.Guid";
    private const string UnsignedSuffix = " unsigned";
    private const string Char = "char";
    private const int GuidCharLength = 36;

    private static readonly Dictionary<string, Row> Rows = BuildRows();

    // Every C# type a row gives, and the Guid of a char of length 36, as it writes it, for Gives.
    private static readonly HashSet<string> Given = BuildGiven();

    /// <summary>The keys of the map: every type name it has a row for.</summary>
    public static IEnumerable<string> Keys => Rows.Keys;

    /// <summary>
    /// The C# type of <paramref name="type" />.  An empty data type is not written by the tool; then
    /// <paramref name="overrideOf" /> is asked by the type's key, then a <c>char</c> of length 36 is a
    /// <c>Guid</c>, then the map's row; a type with no row is unreadable.  Never throws.
    /// </summary>
    /// <remarks>
    /// <paramref name="engine" /> is taken and not read: the two engines share every row.  It is not compared, since
    /// an engine is compared only in a switch.
    /// </remarks>
    public static TypeMapping Map(MySqlType type, DatabaseEngine engine, MySqlOverrideOf? overrideOf = null)
    {
        _ = engine;
        var key = KeyOf(type);
        if (string.IsNullOrEmpty(type.DataType))
        {
            return TypeMapping.Failed(TypeMappingKind.NotWrittenByTheTool, key);
        }

        if (overrideOf?.Invoke(key) is { } overridden)
        {
            return overridden;
        }

        // The key stays char for both, so an override of char covers a char of any length.
        if (type is { Length: GuidCharLength, Unsigned: false } && IsChar(type.DataType))
        {
            return TypeMapping.Mapped(Char, Guid, true);
        }

        return Rows.TryGetValue(key, out var row)
            ? TypeMapping.Mapped(row.Key, row.Text, row.IsValueType)
            : TypeMapping.Failed(TypeMappingKind.Unreadable, key);
    }

    /// <summary>
    /// The key of <paramref name="type" />, as the type override reads it: its data type, then <c>unsigned</c> when
    /// it is.  A type with a row is spelled as the row is.
    /// </summary>
    public static string KeyOf(MySqlType type)
    {
        var key = type.Unsigned ? type.DataType + UnsignedSuffix : type.DataType;
        return Rows.TryGetValue(key, out var row) ? row.Key : key;
    }

    /// <summary>Whether the map gives <paramref name="text" /> for some type: a row's C# type exactly.</summary>
    public static bool Gives(string text) => Given.Contains(text);

    private static bool IsChar(string dataType) => string.Equals(dataType, Char, StringComparison.OrdinalIgnoreCase);

    private static HashSet<string> BuildGiven()
    {
        var given = new HashSet<string>(StringComparer.Ordinal) { Guid };
        foreach (var row in Rows.Values)
        {
            _ = given.Add(row.Text);
        }

        return given;
    }

    private static Dictionary<string, Row> BuildRows()
    {
        var rows = new Dictionary<string, Row>(StringComparer.OrdinalIgnoreCase);

        void Add(string text, bool isValueType, params string[] keys)
        {
            foreach (var key in keys)
            {
                rows.Add(key, new Row(key, text, isValueType));
            }
        }

        Add("sbyte", true, "tinyint");
        Add("byte", true, "tinyint unsigned");
        Add("short", true, "smallint");
        Add("ushort", true, "smallint unsigned");
        Add("int", true, "mediumint", "int");
        Add("uint", true, "mediumint unsigned", "int unsigned");
        Add("long", true, "bigint");
        Add("ulong", true, "bigint unsigned");
        Add(StringKeyword, false, Char, "varchar", "text");
        return rows;
    }

    private sealed record Row(string Key, string Text, bool IsValueType);
}
