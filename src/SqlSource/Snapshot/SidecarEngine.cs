namespace SqlSource.Snapshot;

/// <summary>
/// The engine of an entry, as the reader and the describer revision choose by it: one member for each name of
/// <see cref="SidecarValues.Engine" />, and <see cref="Other" /> for any name this version does not know.
/// <see cref="SidecarEngines.Of" /> reads a name.  A new engine is a member and its arm there, and IDE0072 then lists
/// each switch over it.
/// </summary>
internal enum SidecarEngine
{
    /// <summary>An engine this version does not know, whose types are each an <see cref="OtherEngineType" />.</summary>
    Other,

    /// <summary><see cref="SidecarValues.Engine.Postgres" />.</summary>
    Postgres,

    /// <summary><see cref="SidecarValues.Engine.SqlServer" />.</summary>
    SqlServer,

    /// <summary><see cref="SidecarValues.Engine.MySql" />.</summary>
    MySql,

    /// <summary><see cref="SidecarValues.Engine.MariaDb" />.</summary>
    MariaDb,
}
