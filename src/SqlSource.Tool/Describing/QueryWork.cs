using SqlSource.Parsing;
using SqlSource.Snapshot;
using SqlSource.Tool.Describing.Describers;
using SqlSource.Tool.Planning;

namespace SqlSource.Tool.Describing;

/// <summary>
/// One query of a run, and what the run has done with it so far.  <see cref="RunDecisions" /> makes it and
/// <see cref="DatabaseRuns" /> moves it from <see cref="QueryState.ToDescribe" /> to its end.
/// </summary>
internal sealed class QueryWork(
    PlannedQuery planned,
    SqlDialectChoice dialectChoice,
    QueryState state,
    SidecarEntry? entry = null
)
{
    public PlannedQuery Planned { get; } = planned;

    /// <summary>
    /// The choice its file was read by, options and server version included, which its describe request carries: a
    /// planned query does not know its file, and a database's dialect is not one file's choice.
    /// </summary>
    public SqlDialectChoice DialectChoice { get; } = dialectChoice;

    public QueryState State { get; set; } = state;

    /// <summary>The entry the file's target holds for the query: the kept one, or the new one.</summary>
    public SidecarEntry? Entry { get; set; } = entry;

    /// <summary>
    /// Why the describer refused the query, with the connection's secret removed; null for a query it did not
    /// refuse.  <c>diagnose</c> puts it in the bundle of a refused query.
    /// </summary>
    public DescribeFailure? Failure { get; set; }

    /// <summary>
    /// Whether <c>--check</c> reported a difference at the query, or at the whole of its sidecar.  The summary of
    /// a check counts it.
    /// </summary>
    public bool Differs { get; set; }
}
