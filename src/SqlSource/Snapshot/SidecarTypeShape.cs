namespace SqlSource.Snapshot;

/// <summary>
/// The record a <see cref="SidecarType" /> is, which the writer, the comparer and the typer switch on, so that a new
/// record is IDE0072 or IDE0010 at each of them until it is named.  Each record gives its own in
/// <see cref="SidecarType.Shape" />.
/// </summary>
internal enum SidecarTypeShape
{
    /// <summary><see cref="OtherEngineType" />.</summary>
    OtherEngine,

    /// <summary><see cref="PostgresType" />.</summary>
    Postgres,

    /// <summary><see cref="SqlServerType" />.</summary>
    SqlServer,

    /// <summary><see cref="MySqlType" />.</summary>
    MySql,
}
