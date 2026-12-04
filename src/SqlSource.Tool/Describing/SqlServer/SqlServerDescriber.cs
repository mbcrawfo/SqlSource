using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SqlSource.Parsing;
using SqlSource.Tool.Describing.Describers;
using SqlSource.Tool.Logging;

namespace SqlSource.Tool.Describing.SqlServer;

/// <summary>
/// Asks a SQL Server to describe queries, through Microsoft.Data.SqlClient.  The real host registers it, so the
/// released tool describes the queries of the <c>mssql</c> dialect.
/// </summary>
internal sealed class SqlServerDescriber : IQueryDescriber
{
    public SqlDialect Dialect => SqlDialect.SqlServer;

    /// <summary>The table match's decision: SQL Server describes nullability without a plan, and walks none.</summary>
    public IReadOnlyList<string> DecisionEvents { get; } = [DescriberEvents.TableMatch];

    public IReadOnlyList<string> SecretsOf(string connection, Func<string, string?> getEnvironmentVariable) =>
        SqlServerConnection.SecretsOf(connection);

    public string? RewriteOf(string connection) => SqlServerConnection.RewriteOf(connection);

    public Task<Outcome<IDescribeSession, DescribeFailure>> OpenAsync(
        OpenRequest request,
        IRunLog log,
        CancellationToken cancellationToken
    ) => SqlServerSession.OpenAsync(request, log, cancellationToken);
}
