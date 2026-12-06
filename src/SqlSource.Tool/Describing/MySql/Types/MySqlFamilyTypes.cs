using System.Globalization;
using SqlSource.Snapshot;

namespace SqlSource.Tool.Describing.MySql.Types;

/// <summary>
/// Maps the wire definition of a column or a parameter to a <see cref="MySqlType" />: the one mapping of the family
/// describer.
/// </summary>
/// <remarks>
/// The rows are the five integer types, unsigned by flag 32 and at any length; <c>char</c> (wire <c>STRING</c>, 254,
/// neither flag 256, <c>ENUM</c>, nor 2048, <c>SET</c>), <c>varchar</c> (wire <c>VAR_STRING</c>, 253, or
/// <c>VARCHAR</c>, 15) and <c>text</c> (wire <c>BLOB</c>, 252, of length 262140), each of a character set that is not
/// 63, the binary one.  A length is in bytes, and a text's characters are its length divided by four, because the
/// driver asks for <c>utf8mb4</c> on every connection; a length that four does not divide is refused.  Everything else
/// is refused, by the wire type's name.
/// </remarks>
internal static class MySqlFamilyTypes
{
    private const int BinaryCharacterSet = 63;
    private const int UnsignedFlag = 32;
    private const int EnumFlag = 256;
    private const int SetFlag = 2048;
    private const long TextLength = 262140;
    private const int BytesPerCharacter = 4;

    /// <summary>The type of a definition, or the name of its wire type when the describer does not read it.</summary>
    public static Outcome<MySqlType, string> FromDefinition(MySqlFamilyColumnDefinition definition)
    {
        var isUnsigned = (definition.Flags & UnsignedFlag) != 0;
        var text = definition.CharacterSet != BinaryCharacterSet;
        var type = definition.Type switch
        {
            1 => Of("tinyint", isUnsigned, null),
            2 => Of("smallint", isUnsigned, null),
            9 => Of("mediumint", isUnsigned, null),
            3 => Of("int", isUnsigned, null),
            8 => Of("bigint", isUnsigned, null),
            254 when text && (definition.Flags & (EnumFlag | SetFlag)) == 0 => Characters(
                "char",
                definition.ColumnLength
            ),
            253 or 15 when text => Characters("varchar", definition.ColumnLength),
            252 when text && definition.ColumnLength == TextLength => Of("text", false, null),
            _ => null,
        };

        return type is null
            ? Outcome<MySqlType, string>.Failed(WireName(definition.Type))
            : Outcome<MySqlType, string>.Of(type);
    }

    /// <summary>The protocol's name of a wire type, or its digits for a number that has none here.</summary>
    public static string WireName(int type) =>
        type switch
        {
            0 => "DECIMAL",
            1 => "TINY",
            2 => "SHORT",
            3 => "LONG",
            4 => "FLOAT",
            5 => "DOUBLE",
            6 => "NULL",
            7 => "TIMESTAMP",
            8 => "LONGLONG",
            9 => "INT24",
            10 => "DATE",
            11 => "TIME",
            12 => "DATETIME",
            13 => "YEAR",
            15 => "VARCHAR",
            16 => "BIT",
            242 => "VECTOR",
            245 => "JSON",
            246 => "NEWDECIMAL",
            247 => "ENUM",
            248 => "SET",
            249 => "TINY_BLOB",
            250 => "MEDIUM_BLOB",
            251 => "LONG_BLOB",
            252 => "BLOB",
            253 => "VAR_STRING",
            254 => "STRING",
            255 => "GEOMETRY",
            _ => type.ToString(CultureInfo.InvariantCulture),
        };

    /// <summary>
    /// The record as the catalog's reading of a column gives it: <c>Name</c> is the data type, then <c>unsigned</c>, or
    /// <c>(length)</c> for a <c>char</c> or a <c>varchar</c>.
    /// </summary>
    public static MySqlType Of(string dataType, bool isUnsigned, int? length)
    {
        var name = dataType;
        if (isUnsigned)
        {
            name += " unsigned";
        }

        if (length is not null && dataType is "char" or "varchar")
        {
            name += $"({length.Value.ToString(CultureInfo.InvariantCulture)})";
        }

        return new MySqlType(name, dataType, isUnsigned, length, null, null, null, null);
    }

    private static MySqlType? Characters(string dataType, long bytes) =>
        bytes > 0 && bytes % BytesPerCharacter == 0 && bytes / BytesPerCharacter <= int.MaxValue
            ? Of(dataType, false, (int)(bytes / BytesPerCharacter))
            : null;
}
