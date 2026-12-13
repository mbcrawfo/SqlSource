using System;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Shouldly;
using SqlSource.Tool.Describing.Describers;
using SqlSource.Tool.Describing.MySql;
using Xunit;

namespace SqlSource.Tool.Tests.Describing.MySql;

// What a call answers when the connection under it ends: MySqlConnector gives a session the server ended as an
// IOException, its MySqlEndOfStreamException, or, when the socket's read is aborted, as on Windows against a session
// MariaDB 10.11 killed, as the socket's own SocketException.  Each is the lost connection, and the cancellation once
// the token is cancelled.  No server is needed: the call throws what the driver would.
public sealed class MySqlFamilyLiveTests
{
    public static TheoryData<string> Thrown { get; } = new("io", "socket");

    [Theory]
    [MemberData(nameof(Thrown))]
    public async Task AnswerAsync_ConnectionEnded_IsTheLostConnection(string thrown)
    {
        var answer = await MySqlFamilyLive.AnswerAsync<MySqlFamilyServerError?>(
            () => throw ExceptionOf(thrown),
            static _ => throw new InvalidOperationException("Not a MySqlException."),
            static error => error,
            CancellationToken.None
        );

        answer.ShouldBe(new MySqlFamilyServerError(0, null, ConnectionTexts.LostConnection));
    }

    [Theory]
    [MemberData(nameof(Thrown))]
    public async Task AnswerAsync_ConnectionEndedOnceTheTokenIsCancelled_ThrowsOperationCanceledWithTheToken(
        string thrown
    )
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        var exception = await Should.ThrowAsync<OperationCanceledException>(
            MySqlFamilyLive.AnswerAsync<MySqlFamilyServerError?>(
                () => throw ExceptionOf(thrown),
                static _ => throw new InvalidOperationException("Not a MySqlException."),
                static error => error,
                cancellation.Token
            )
        );

        exception.CancellationToken.ShouldBe(cancellation.Token);
    }

    private static Exception ExceptionOf(string thrown) =>
        thrown switch
        {
            "io" => new IOException("An expected end of stream."),
            "socket" => new SocketException((int)SocketError.ConnectionAborted),
            _ => throw new ArgumentOutOfRangeException(nameof(thrown), thrown, "Not an exception of the theory."),
        };
}
