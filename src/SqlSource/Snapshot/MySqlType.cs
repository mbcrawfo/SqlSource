namespace SqlSource.Snapshot;

/// <summary>A MySQL or MariaDB type, one record for both engines.</summary>
/// <param name="Name">The type as the catalog's <c>COLUMN_TYPE</c> spells a column of it, lower case.</param>
/// <param name="DataType">The type's one word, as <c>DATA_TYPE</c> gives it: the type's identity.</param>
/// <param name="Unsigned">Whether the type is unsigned.</param>
/// <param name="Length">
/// The characters of a <c>char</c> or a <c>varchar</c>, the bytes of a <c>binary</c> or a <c>varbinary</c>, the bits
/// of a <c>bit</c>, or null.
/// </param>
/// <param name="Precision">The precision of a <c>decimal</c>, or null.</param>
/// <param name="Scale">The scale of a <c>decimal</c>, or null.</param>
/// <param name="FractionalSeconds">
/// The fractional seconds of a <c>time</c>, a <c>datetime</c> or a <c>timestamp</c>, or null for none.
/// </param>
/// <param name="Labels">The labels of an <c>enum</c> or a <c>set</c>, in order, when the catalog gave them.</param>
internal sealed record MySqlType(
    string Name,
    string DataType,
    bool Unsigned,
    int? Length,
    int? Precision,
    int? Scale,
    int? FractionalSeconds,
    EquatableArray<string>? Labels
) : SidecarType(Name)
{
    internal override SidecarTypeShape Shape => SidecarTypeShape.MySql;
}
