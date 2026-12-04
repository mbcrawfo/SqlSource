using System;
using SqlSource.Settings;

namespace SqlSource.Parsing;

/// <summary>
/// The switch for the engines not yet released: off unless the <c>SqlSourceUnreleasedEngines</c> build property is
/// <c>true</c>.  It is always an argument and never a static, and no parameter of this type has a default value, so
/// that removing it at launch makes the build list every place that reads it.  <see cref="Holds" /> is the one place
/// that says which engines it covers.
/// </summary>
/// <param name="On">Whether the unreleased engines count.</param>
internal readonly record struct UnreleasedEngines(bool On)
{
    /// <summary>The name of the build property.</summary>
    public const string PropertyName = "SqlSourceUnreleasedEngines";

    /// <summary>The switch off, as every build without the property has it.  Written out at a call.</summary>
    public static UnreleasedEngines Off { get; } = new(false);

    /// <summary>
    /// The switch a property's value gives: on for <c>true</c>, ignoring case, and off for anything else, a missing
    /// value included.
    /// </summary>
    public static UnreleasedEngines Of(string? value) =>
        new(string.Equals(value, "true", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Whether the engine is one the switch covers.  A switch that names each engine, so that adding one fails the
    /// build here.
    /// </summary>
    public static bool Holds(DatabaseEngine engine) =>
        engine switch
        {
            DatabaseEngine.PostgreSql => false,
            DatabaseEngine.SqlServer => false,
            _ => throw UnexpectedEnumValueException.Of(engine),
        };
}
