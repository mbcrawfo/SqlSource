using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Shouldly;
using SqlSource.Parsing;
using SqlSource.Tool;
using SqlSource.Tool.Describing.Capture;
using SqlSource.Tool.Describing.Describers;
using SqlSource.Tool.Describing.MySql;
using SqlSource.Tool.Logging;
using SqlSource.Tool.Testing;

namespace SqlSource.DatabaseTests.MySqlFamily.Describer;

// Sessions of the describer of MySQL's family for a container test, on the database fixtures, opened through
// Describers.OpenAsync by the describer of the fixture's dialect unless the test names the other.
internal static class Sessions
{
    // The two dialects of the family, of which the fixture's is one.
    private static readonly SqlDialect[] FamilyDialects = [SqlDialect.MySql, SqlDialect.MariaDb];

    // The dialect of the family's other engine, whose describer the run's server is not for.
    public static SqlDialect OtherDialect =>
        FamilyDialects.Single(static dialect => dialect != FamilyDatabases.Dialect);

    public static Task<Outcome<IDescribeSession, DescribeFailure>> OpenAsync(
        string connection,
        IDescribeExchange? exchange = null,
        SqlDialect? dialect = null,
        CancellationToken? cancellationToken = null,
        IRunLog? log = null
    ) =>
        new MySqlFamilyDescriber(dialect ?? FamilyDatabases.Dialect).OpenAsync(
            FamilyDatabases.Database,
            connection,
            exchange,
            log,
            cancellationToken: cancellationToken
        );

    // A session that must open, as the describer's own type.
    public static async Task<MySqlFamilySession> OpenSessionAsync(string connection)
    {
        var opened = await OpenAsync(connection);
        opened.Failure.ShouldBeNull(opened.Failure?.Descriptor.Id);
        return opened.Value.ShouldBeOfType<MySqlFamilySession>();
    }

    // A session that may open or not, through a capture of every call over the live exchange.
    public static async Task<(
        Outcome<IDescribeSession, DescribeFailure> Opened,
        DescribeCapture Capture
    )> OpenCapturedAsync(string connection, IRunLog? log = null)
    {
        var capture = new DescribeCapture(SqlDialectName.Canonical(FamilyDatabases.Dialect));
        var opened = await OpenAsync(connection, new CapturingExchange(LiveExchange.Instance, capture), log: log);
        return (opened, capture);
    }
}
