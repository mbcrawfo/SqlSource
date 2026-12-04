using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SqlSource.Parsing;
using SqlSource.Tool.Describing.Describers;
using SqlSource.Tool.Logging;

namespace SqlSource.Tool.Tests;

// A describer of the dialect that the test gives, which throws when it is asked anything: for a test of what a
// registry holding a describer of a dialect decides, as of MySQL or MariaDB, which no describer of this version
// describes.
internal sealed class UnaskedDescriber(SqlDialect dialect) : IQueryDescriber
{
    public SqlDialect Dialect => dialect;

    public IReadOnlyList<string> DecisionEvents => [];

    public IReadOnlyList<string> SecretsOf(string connection, Func<string, string?> getEnvironmentVariable) =>
        throw new NotSupportedException();

    public string? RewriteOf(string connection) => throw new NotSupportedException();

    public Task<Outcome<IDescribeSession, DescribeFailure>> OpenAsync(
        OpenRequest request,
        IRunLog log,
        CancellationToken cancellationToken
    ) => throw new NotSupportedException();
}
