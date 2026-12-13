using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using SqlSource.Parsing;
using SqlSource.Tool;
using SqlSource.Tool.Describing.Capture;
using SqlSource.Tool.Describing.Describers;
using SqlSource.Tool.Testing;
using Xunit;

namespace SqlSource.DatabaseTests.MySqlFamily.Describer;

// The describe of a text that the server refuses with an error whose message names an account, for ErrorTests and for
// the tests of one engine's own numbers in its project.
internal static class RefusedDescribes
{
    private const string Query = "Refused";

    // The describe of the text through a session of the account, with the run's log and a capture of every call: the
    // text is refused, and neither the failure, nor the log, nor the capture holds any of the names, or an "@".
    public static async Task<DescribeFailure> DescribeNamingNothingAsync(
        string connection,
        string sql,
        params string[] names
    )
    {
        var log = new RecordingLog();
        var (opened, capture) = await Sessions.OpenCapturedAsync(connection, log);
        await using var session = opened.Value.ShouldNotBeNull(opened.Failure?.Descriptor.Id);

        var described = await session.DescribeAsync(Request(sql), TestContext.Current.CancellationToken);

        var failure = ShouldBeRejected(described);
        var held = new[]
        {
            string.Join('\n', failure.Arguments.Concat(failure.ServerLines).Append(failure.Help)),
            string.Join('\n', log.Events.Select(static logged => $"{logged.Name} {string.Join(' ', logged.Members)}")),
            CaptureJson.Write(capture),
        };
        foreach (var text in held)
        {
            text.ShouldNotContain("@");
            foreach (var name in names)
            {
                text.ShouldNotContain(name);
            }
        }

        return failure;
    }

    public static DescribeFailure ShouldBeRejected(Outcome<QueryDescription, DescribeFailure> described)
    {
        described.Value.ShouldBeNull();
        var failure = described.Failure.ShouldNotBeNull();
        failure.Descriptor.Id.ShouldBe("SQLSRC225");
        failure.Step.ShouldBe(DescribeStep.DescribeColumns);
        return failure;
    }

    public static DescribeRequest Request(string sql) =>
        new(Query, sql, EquatableArray<SqlQueryParameter>.Empty, FamilyDatabases.Dialect);
}
