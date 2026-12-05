using System;
using Microsoft.CodeAnalysis.Text;

namespace SqlSource.Snapshot;

/// <summary>
/// The description of one query.  A member is nullable wherever a reader may find <c>null</c> or nothing.
/// </summary>
/// <param name="Name">The query's name: the entry's key.</param>
/// <param name="NameSpan">
/// Where the key is in the text that was read, quotes included.  <c>default</c> in an entry the tool builds; the
/// writer does not read it.
/// </param>
/// <param name="Hash">The hash of the query that was described.</param>
/// <param name="DescriberRevision">
/// The revision of the engine's describer that described the query.  An entry is current only when it is the revision
/// of its engine now.  A file without the key is read as <see cref="DescriberRevisions.OfUnrevised" /> says, from
/// its tool version.
/// </param>
/// <param name="ToolVersion">
/// The version of the tool that described the query, as <c>major.minor.patch</c>.  Informational for currency: the
/// file's version is that of its last write, and a git merge can put beside it an entry that another version wrote.
/// </param>
/// <param name="Engine">The canonical name of the engine, which picks the shape of every type in the entry.</param>
/// <param name="Database">The logical name of the database the query was described against.</param>
/// <param name="ServerVersion">The server's version.  Informational.</param>
/// <param name="ResultKind">Whether the statement produces rows.</param>
/// <param name="MatchesTable">The table whose column list the result is, or null.</param>
/// <param name="Plan">Whether the nullability plan walk ran.  Provenance, kept as written.</param>
/// <param name="TableMatch">The first failing check of the table match.  Provenance, kept as written.</param>
/// <param name="Parameters">The parameters, in order.</param>
/// <param name="Columns">The columns, in order.  Null when there are no rows.</param>
internal sealed record SidecarEntry(
    string Name,
    TextSpan NameSpan,
    string Hash,
    int DescriberRevision,
    string ToolVersion,
    string Engine,
    string? Database,
    string? ServerVersion,
    SidecarResultKind ResultKind,
    SidecarTable? MatchesTable,
    string? Plan,
    string? TableMatch,
    EquatableArray<SidecarParameter> Parameters,
    EquatableArray<SidecarColumn>? Columns
)
{
    /// <summary>
    /// Whether the entry describes the query with this hash against this database, and the describer of its engine
    /// has not been revised since: an entry of another revision is never kept.  The tool's version does not decide.
    /// The name of a database is compared ignoring case: two names that differ only in case read one connection
    /// variable.
    /// </summary>
    /// <param name="hash">The query's hash.</param>
    /// <param name="database">The database the query is described against.</param>
    /// <param name="unreleased">
    /// Whether the entry is asked for a file of an engine not yet released, past a gate: see
    /// <see cref="DescriberRevisions.Of" />.
    /// </param>
    public bool IsCurrentFor(string hash, string database, bool unreleased) =>
        string.Equals(Hash, hash, StringComparison.Ordinal)
        && DatabaseName.Comparer.Equals(Database, database)
        && DescriberRevisions.Of(Engine, unreleased) == DescriberRevision;
}
