using System;
using Shouldly;
using SqlSource.Generation.Methods;
using SqlSource.Testing.Generator;
using Xunit;
using static SqlSource.Tests.Generation.Emitting.QueryMethods.QueryMethodCases;

namespace SqlSource.Tests.Generation.Emitting.QueryMethods;

public sealed class QueryMethodWriterOpenConnectionTests
{
    // Under open-connection=off the method refuses a connection that is not open, right after the checks of its
    // arguments, and neither opens nor closes it, so nothing is left for a finally to do.
    [Fact]
    public void Append_OpenConnectionOff_IsTheWholeMethod()
    {
        var text = Write(GetUser with { OpensConnection = false, Input = null });

        text[text.IndexOf("{\n    global::", StringComparison.Ordinal)..]
            .ShouldBe(
                GeneratedFile.Joined(
                    """
                    {
                        global::System.ArgumentNullException.ThrowIfNull(connection);
                        global::System.ArgumentException.ThrowIfNullOrWhiteSpace(orderBy);
                        if ((connection.State & global::System.Data.ConnectionState.Open) == 0)
                        {
                            throw new global::System.InvalidOperationException(↩
                    "The connection given to the query 'GetUser' is not open; its state is " + connection.State + ".");
                        }

                        var sql = string.Create(
                            checked(51 + orderBy.Length),
                            orderBy,
                            static (span, state) =>
                            {
                                "SELECT id, name FROM users WHERE id = @id ORDER BY ".CopyTo(span);
                                span = span.Slice(51);
                                state.CopyTo(span);
                            }
                        );
                        var command = connection.CreateCommand();
                        await using var commandScope = ↩
                    global::System.Threading.Tasks.TaskAsyncEnumerableExtensions.ConfigureAwait(command, false);
                        #pragma warning disable CA2100 // The text of a token is the caller's own choice.
                        command.CommandText = sql;
                        #pragma warning restore CA2100
                        command.Transaction = transaction;
                        if (commandTimeout.HasValue)
                        {
                            command.CommandTimeout = commandTimeout.Value;
                        }

                        var reader = await command.ExecuteReaderAsync(↩
                    global::System.Data.CommandBehavior.Default, cancellationToken).ConfigureAwait(false);
                        await using var readerScope = ↩
                    global::System.Threading.Tasks.TaskAsyncEnumerableExtensions.ConfigureAwait(reader, false);
                        if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                        {
                            return null;
                        }

                        var row = new global::App.GetUserDto(reader.GetFieldValue<int>(0), ↩
                    reader.IsDBNull(1) ? default(string?) : reader.GetFieldValue<string>(1));
                        if (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                        {
                            throw new global::SqlSource.UnexpectedRowCountException("GetUser", true);
                        }

                        return row;
                    }

                    """
                )
            );
    }

    [Fact]
    public void Append_OpenConnectionOffSynchronous_ChecksWithoutOpening()
    {
        var text = Write(GetUser with { OpensConnection = false, Synchrony = MethodSynchrony.Synchronous });

        text.ShouldContain(ConnectionCheck("    "));
        text.ShouldNotContain(".Open()");
        text.ShouldNotContain(".Close()");
        ShouldNotAwait(text);
    }

    // A stream checks when its loop starts, inside the iterator, so a connection that is closed between the call and
    // the loop is refused too.
    [Fact]
    public void Append_OpenConnectionOffStreams_ChecksInsideTheIterator()
    {
        var text = Write(Stream with { OpensConnection = false });

        text.ShouldContain("cancellationToken)\n    {\n" + ConnectionCheck("        "));
        text.IndexOf(ConnectionCheck("        "), StringComparison.Ordinal)
            .ShouldBeGreaterThan(text.IndexOf("static async ", StringComparison.Ordinal));
        text.ShouldNotContain("OpenAsync");
        text.ShouldNotContain("CloseAsync");
    }

    // A connection that closes completes its transaction, so the other order would blame the transaction.
    [Fact]
    public void Append_OpenConnectionOffOnSqlServer_ChecksBeforeTheCompletedTransaction()
    {
        Write(SqlServerGetUser with { OpensConnection = false })
            .ShouldContain(ConnectionCheck("    ") + "\n" + CompletedTransactionCheck("    "));
        Write(SqlServerStream with { OpensConnection = false })
            .ShouldContain(ConnectionCheck("        ") + "\n" + CompletedTransactionCheck("        "));
    }

    [Fact]
    public void Append_OpenConnectionOff_DocumentsTheConnectionAndTheException()
    {
        const string Exception =
            "/// <exception cref=\"global::System.InvalidOperationException\">"
            + "The connection is not open.</exception>\n";

        var text = Write(GetUser with { OpensConnection = false });
        var stream = Write(Stream with { OpensConnection = false });

        text.ShouldContain(
            "/// <param name=\"connection\">The connection to run the query on.  It must be open.</param>\n"
        );
        text.ShouldContain(Exception);
        stream.ShouldContain(
            "/// <param name=\"connection\">The connection to run the query on.  "
                + "It must be open when the loop starts.</param>\n"
        );
        stream.ShouldContain(Exception);
    }

    // The refusal of a connection that is not open by a method of GetUser under open-connection=off, at an indent.
    private static string ConnectionCheck(string indent) =>
        indent
        + "if ((connection.State & global::System.Data.ConnectionState.Open) == 0)\n"
        + indent
        + "{\n"
        + indent
        + "    throw new global::System.InvalidOperationException("
        + "\"The connection given to the query 'GetUser' is not open; its state is \" + connection.State + \".\");\n"
        + indent
        + "}\n";
}
