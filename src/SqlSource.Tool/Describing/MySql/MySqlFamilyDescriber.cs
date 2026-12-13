using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SqlSource.Parsing;
using SqlSource.Tool.Describing.Describers;
using SqlSource.Tool.Logging;

namespace SqlSource.Tool.Describing.MySql;

/// <summary>
/// Asks a server of MySQL's family to describe queries, through MySqlConnector: one instance for the <c>mysql</c>
/// dialect and one for <c>mariadb</c>, which differ by their <see cref="MySqlFlavour" /> alone.
/// </summary>
/// <param name="dialect">The dialect of the databases it describes, <c>mysql</c> or <c>mariadb</c>.</param>
/// <exception cref="ArgumentOutOfRangeException">The dialect is none of the family's.</exception>
internal sealed class MySqlFamilyDescriber(SqlDialect dialect) : IQueryDescriber
{
    private readonly MySqlFlavour _flavour = MySqlFlavour.Of(dialect);

    public SqlDialect Dialect => _flavour.Dialect;

    /// <summary>The family's decisions, <see cref="MySqlFamilyEvents.Decisions" />.</summary>
    public IReadOnlyList<string> DecisionEvents => MySqlFamilyEvents.Decisions;

    /// <summary>
    /// The passwords of the value, as <see cref="MySqlFamilyConnection.SecretsOf" /> reads them.  The environment is
    /// not asked: MySqlConnector reads no password from it.
    /// </summary>
    public IReadOnlyList<string> SecretsOf(string connection, Func<string, string?> getEnvironmentVariable) =>
        MySqlFamilyConnection.SecretsOf(connection);

    public string? RewriteOf(string connection) => MySqlFamilyConnection.RewriteOf(connection);

    /// <summary>
    /// Opens a session with one database.  <c>open</c> writes no event of its own, since <c>database.open</c> holds
    /// its answer; the session writes one for each later call.
    /// </summary>
    public Task<Outcome<IDescribeSession, DescribeFailure>> OpenAsync(
        OpenRequest request,
        IRunLog log,
        CancellationToken cancellationToken
    ) => MySqlFamilySession.OpenAsync(_flavour, request, log, cancellationToken);
}
