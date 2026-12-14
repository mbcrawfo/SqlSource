using System.Collections.Generic;
using System.Linq;
using SqlSource.Tool.Logging;

namespace SqlSource.Tool.Describing.MySql;

/// <summary>
/// The events of the describer of MySQL's family, each built in one place: what a call asked and what the server
/// answered, as the capture holds it.
/// </summary>
/// <remarks>
/// The names are written without the engine: the log a describer is given puts the engine's name before each, and
/// removes the connection's value from every string.  A member is added and never renamed.  Every event has the name of
/// the query as its first member, <c>query</c>.  <c>open</c> has no event of its own: the run's <c>database.open</c>
/// records what the session knows of its server.
/// </remarks>
internal static class MySqlFamilyEvents
{
    private const string Duration = "durationMs";

    /// <summary>
    /// The names of the family's decision events, each from the constant its writer uses.  A replay prints the events
    /// of these names and no other.  <c>driver</c> is never one.  No unit has added a name yet.
    /// </summary>
    public static IReadOnlyList<string> Decisions { get; } = [];

    /// <summary>
    /// <c>prepare</c>: the SQL as it was sent and the names of its parameters, then the number of statements and the
    /// definitions of the columns and the parameters, or the error.
    /// </summary>
    public static void Prepare(
        IRunLog log,
        string query,
        MySqlFamilyPrepareRequest request,
        MySqlFamilyPrepareAnswer answer,
        long durationMs
    )
    {
        LogMember[] asked =
        [
            new("query", query),
            new("sql", request.Sql),
            new("names", LogValue.ListOfTexts(request.Parameters)),
        ];
        LogMember[] answered = answer.Error is { } error
            ? [new("error", ErrorOf(error))]
            :
            [
                new("statements", LogValue.Of(answer.Statements)),
                new("columns", DefinitionsOf(answer.Columns)),
                new("parameters", DefinitionsOf(answer.Parameters)),
            ];
        log.Write(MySqlFamilyCallNames.Prepare, [.. asked, .. answered, new(Duration, durationMs)]);
    }

    private static LogValue ErrorOf(MySqlFamilyServerError error) =>
        LogValue.MapOf(new("number", error.Number), new("sqlState", error.SqlState), new("message", error.Message));

    private static LogValue DefinitionsOf(IReadOnlyList<MySqlFamilyColumnDefinition>? definitions) =>
        LogValue.ListOf((definitions ?? []).Select(DefinitionOf));

    private static LogValue DefinitionOf(MySqlFamilyColumnDefinition definition) =>
        LogValue.MapOf(
            new("schema", definition.Schema),
            new("table", definition.Table),
            new("orgTable", definition.OrgTable),
            new("name", definition.Name),
            new("orgName", definition.OrgName),
            new("characterSet", definition.CharacterSet),
            new("columnLength", definition.ColumnLength),
            new("type", definition.Type),
            new("flags", definition.Flags),
            new("decimals", definition.Decimals)
        );
}
