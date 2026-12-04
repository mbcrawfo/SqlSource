using System;
using SqlSource.Generation.Emitting.QueryMethods;

namespace SqlSource.Generation.Types;

/// <summary>
/// The nulls of its own that a driver may give for a read as a type, instead of a C# null.
/// </summary>
[Flags]
internal enum NullValues
{
    /// <summary>The driver has no null of its own for the type.</summary>
    None = 0,

    /// <summary>
    /// <c>DBNull.Value</c> converts to the type by reference: <c>object</c>, <c>IConvertible</c> and
    /// <c>ISerializable</c>.
    /// </summary>
    DbNull = 1,

    /// <summary>The type is or implements <c>System.Data.SqlTypes.INullable</c>, which has a null of its own.</summary>
    SqlNull = 2,
}

/// <summary>The nulls of the texts of the base map and of a converter's database side.</summary>
internal static class KnownNullValues
{
    /// <summary>
    /// The nulls the driver may give for a read as <paramref name="readText" />.  It covers the base map's texts and a
    /// converter's database side, which is always a base map's text.
    /// </summary>
    public static NullValues NullValuesOfText(string readText) =>
        readText switch
        {
            "object" => NullValues.DbNull,
            RowReaderWriter.VectorType => NullValues.SqlNull,
            _ => NullValues.None,
        };
}
