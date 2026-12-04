using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using Shouldly;
using SqlSource.Generation.Emitting.QueryMethods;
using SqlSource.Generation.Methods;
using SqlSource.Settings;
using SqlSource.Testing.Generator;
using SqlSource.Testing.Snapshot;
using Xunit;
using static SqlSource.Tests.Generation.Emitting.QueryMethods.QueryMethodCases;

namespace SqlSource.Tests.Generation.Emitting.QueryMethods;

public sealed class ExecutionCapabilityWriterTests
{
    private const string CompletedTransactionDocumentation =
        "/// <exception cref=\"global::System.InvalidOperationException\">"
        + "The transaction has completed: it was committed or rolled back before the query ran.</exception>\n";

    // On SQL Server the later results are read before the method returns, so that an error a later statement raises
    // is thrown rather than lost when the reader is disposed.
    [Fact]
    public void Append_SqlServerShapeMany_DrainsTheLaterResultsBeforeItReturns() =>
        Write(SqlServerGetUser with { Shape = ResultShape.Many, Collection = CollectionKind.Array })
            .ShouldContain(
                "            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))\n"
                    + "            {\n"
                    + "                rows.Add(new global::App.GetUserDto(reader.GetFieldValue<int>(0), "
                    + "reader.IsDBNull(1) ? default(string?) : reader.GetFieldValue<string>(1)));\n"
                    + "            }\n"
                    + "\n"
                    + Drain("            ")
                    + "\n"
                    + "            return rows.ToArray();\n"
                    + "        }\n"
                    + DatabaseErrorCheck("        ")
                    + TransactionCheck("        ")
                    + "    }\n"
                    + "    finally\n"
            );

    // The method's own exception, for no row or for a second, is thrown as it is: only the return drains.
    [Fact]
    public void Append_SqlServerShapeOne_DrainsAfterTheSecondRead()
    {
        var text = Write(SqlServerGetUser with { Shape = ResultShape.One });

        text.ShouldContain(
            "            if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))\n"
                + "            {\n"
                + "                throw new global::SqlSource.UnexpectedRowCountException(\"GetUser\", false);\n"
                + "            }\n"
        );
        text.ShouldContain(
            "            if (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))\n"
                + "            {\n"
                + "                throw new global::SqlSource.UnexpectedRowCountException(\"GetUser\", true);\n"
                + "            }\n"
                + "\n"
                + Drain("            ")
                + "\n"
                + "            return row;\n"
                + "        }\n"
                + DatabaseErrorCheck("        ")
                + TransactionCheck("        ")
        );
        // The catch of the database's error reads the rest of the batch without the token, after a throw.
        Regex
            .Count(text, "NextResultAsync\\(cancellationToken\\)", RegexOptions.None, TimeSpan.FromSeconds(1))
            .ShouldBe(1);
    }

    // No row drains too, so that a later error is thrown rather than hidden behind the null.
    [Fact]
    public void Append_SqlServerShapeOneOptional_DrainsBeforeEachReturn()
    {
        var text = Write(SqlServerGetUser with { Shape = ResultShape.OneOptional });

        text.ShouldContain(
            "            if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))\n"
                + "            {\n"
                + Drain("                ")
                + "\n"
                + "                return null;\n"
                + "            }\n"
        );
        text.ShouldContain(
            "                throw new global::SqlSource.UnexpectedRowCountException(\"GetUser\", true);\n"
                + "            }\n"
                + "\n"
                + Drain("            ")
                + "\n"
                + "            return row;\n"
                + "        }\n"
                + DatabaseErrorCheck("        ")
                + TransactionCheck("        ")
        );
        // The catch of the database's error reads the rest of the batch without the token, after a throw.
        Regex
            .Count(text, "NextResultAsync\\(cancellationToken\\)", RegexOptions.None, TimeSpan.FromSeconds(1))
            .ShouldBe(2);
    }

    // On SQL Server an error the rest of the batch raises, read when the reader is disposed after the method's own
    // exception, can roll back the transaction unannounced, so the whole read is in a try whose catch disposes the
    // reader and, when the transaction is gone, throws an exception that says so.  The database's error has a catch
    // of its own before it, which reads the rest of the batch and reports a rollback that a later error caused; the
    // caller's cancellation is thrown as it is, and a method given no transaction catches nothing.
    [Theory]
    [InlineData(nameof(ResultShape.Many))]
    [InlineData(nameof(ResultShape.One))]
    [InlineData(nameof(ResultShape.OneOptional))]
    public void Append_SqlServerShapeReadingRows_ChecksTheTransactionWhenTheReadFails(string shapeName)
    {
        var text = Write(
            SqlServerGetUser with
            {
                Shape = Enum.Parse<ResultShape>(shapeName),
                Collection = CollectionKind.Array,
            }
        );
        const string Scope =
            "        await using var readerScope = "
            + "global::System.Threading.Tasks.TaskAsyncEnumerableExtensions.ConfigureAwait(reader, false);\n";
        const string TryStart = "        try\n        {\n";
        var end =
            "        }\n" + DatabaseErrorCheck("        ") + TransactionCheck("        ") + "    }\n    finally\n";

        text.ShouldContain(Scope + TryStart);
        text.ShouldContain(end);
        var start = text.IndexOf(Scope + TryStart, StringComparison.Ordinal) + Scope.Length + TryStart.Length;
        var read = text[start..text.IndexOf(end, StringComparison.Ordinal)].Split('\n')[..^1];
        read.ShouldAllBe(line => line.Length == 0 || line.StartsWith("            ", StringComparison.Ordinal));
        read[^1].ShouldStartWith("            return ");
        // The catch of the database's error, the two of its drain, and the catch of the method's own exception.
        Regex.Count(text, "catch \\(", RegexOptions.None, TimeSpan.FromSeconds(1)).ShouldBe(4);
    }

    // Each SQL Server shape that reads rows into a collection or one row says when it throws the exception of a
    // rolled-back transaction, after its own exception or the database's error.
    [Theory]
    [InlineData(nameof(ResultShape.Many))]
    [InlineData(nameof(ResultShape.One))]
    [InlineData(nameof(ResultShape.OneOptional))]
    public void Append_SqlServerShapeReadingRows_DocumentsTheRolledBackTransaction(string shapeName) =>
        Write(SqlServerGetUser with { Shape = Enum.Parse<ResultShape>(shapeName), Collection = CollectionKind.Array })
            .ShouldContain(RolledBackAfterDatabaseErrorDocumentation);

    // A SQL Server stream says when it throws the exception of a rolled-back transaction, after its own exception or
    // the database's error, as a method that reads into a collection does.
    [Fact]
    public void Append_SqlServerStreams_DocumentsTheRolledBackTransaction() =>
        Write(SqlServerStream).ShouldContain(RolledBackAfterDatabaseErrorDocumentation);

    // A PostgreSQL query is one statement, so no error is read after the method's own exception.
    [Theory]
    [InlineData(nameof(ResultShape.Many), nameof(CollectionKind.Array))]
    [InlineData(nameof(ResultShape.One), nameof(CollectionKind.Array))]
    [InlineData(nameof(ResultShape.OneOptional), nameof(CollectionKind.Array))]
    [InlineData(nameof(ResultShape.Many), nameof(CollectionKind.IAsyncEnumerable))]
    public void Append_PostgresShapeReadingRows_DoesNotCheckTheTransaction(string shapeName, string collectionName)
    {
        var text = Write(
            GetUser with
            {
                Shape = Enum.Parse<ResultShape>(shapeName),
                Collection = Enum.Parse<CollectionKind>(collectionName),
            }
        );

        text.ShouldNotContain("TransactionRolledBackException");
        text.ShouldNotContain("catch (");
    }

    // A SQL Server method that reads no rows throws no exception of its own after the query has run.
    [Theory]
    [InlineData(nameof(ResultShape.None))]
    [InlineData(nameof(ResultShape.RowCount))]
    public void Append_SqlServerShapeReadingNoRows_DoesNotCheckTheTransaction(string shapeName)
    {
        var text = Write(SqlServerGetUser with { Shape = Enum.Parse<ResultShape>(shapeName) });

        text.ShouldNotContain("TransactionRolledBackException");
        text.ShouldNotContain("catch (");
    }

    // A PostgreSQL query is one statement, so its reader never has a later result to read.
    [Theory]
    [InlineData(nameof(ResultShape.Many))]
    [InlineData(nameof(ResultShape.One))]
    [InlineData(nameof(ResultShape.OneOptional))]
    public void Append_PostgresShapeReadingRows_DoesNotDrain(string shapeName) =>
        Write(GetUser with { Shape = Enum.Parse<ResultShape>(shapeName) }).ShouldNotContain("NextResultAsync");

    // A transaction that has completed is refused before anything runs, since a command given it would run outside
    // any transaction, on SQL Server, before the SQL is built and the connection opened.
    [Theory]
    [InlineData(nameof(ResultShape.None))]
    [InlineData(nameof(ResultShape.RowCount))]
    [InlineData(nameof(ResultShape.One))]
    [InlineData(nameof(ResultShape.OneOptional))]
    [InlineData(nameof(ResultShape.Many))]
    public void Append_SqlServerEachShape_RefusesACompletedTransactionBeforeItOpensTheConnection(string shapeName)
    {
        var text = Write(
            SqlServerGetUser with
            {
                Shape = Enum.Parse<ResultShape>(shapeName),
                Collection = CollectionKind.Array,
            }
        );

        text.ShouldContain(
            "    global::System.ArgumentException.ThrowIfNullOrWhiteSpace(orderBy);\n"
                + CompletedTransactionCheck("    ")
                + "\n"
                + "    var sql = string.Create(\n"
        );
        Regex
            .Count(
                text,
                "transaction is not null && transaction\\.Connection is null",
                RegexOptions.None,
                TimeSpan.FromSeconds(1)
            )
            .ShouldBe(1);
        text.IndexOf(CompletedTransactionCheck("    "), StringComparison.Ordinal)
            .ShouldBeLessThan(text.IndexOf("var wasClosed", StringComparison.Ordinal));
    }

    // A streaming method checks when its loop starts, inside the iterator, so a transaction that completes between the
    // call and the loop is refused too.
    [Fact]
    public void Append_SqlServerStreams_RefusesACompletedTransactionInsideTheIterator()
    {
        var text = Write(SqlServerStream);

        text.ShouldContain(
            "[global::System.Runtime.CompilerServices.EnumeratorCancellation] "
                + "global::System.Threading.CancellationToken cancellationToken)\n"
                + "    {\n"
                + CompletedTransactionCheck("        ")
                + "\n"
                + "        var sql = string.Create(\n"
        );
        text.IndexOf(CompletedTransactionCheck("        "), StringComparison.Ordinal)
            .ShouldBeGreaterThan(text.IndexOf("static async ", StringComparison.Ordinal));
        text.IndexOf(CompletedTransactionCheck("        "), StringComparison.Ordinal)
            .ShouldBeLessThan(text.IndexOf("var wasClosed", StringComparison.Ordinal));
    }

    // Each SQL Server method says that it refuses a transaction that has completed.
    [Theory]
    [InlineData(nameof(ResultShape.None), nameof(CollectionKind.Array))]
    [InlineData(nameof(ResultShape.RowCount), nameof(CollectionKind.Array))]
    [InlineData(nameof(ResultShape.One), nameof(CollectionKind.Array))]
    [InlineData(nameof(ResultShape.OneOptional), nameof(CollectionKind.Array))]
    [InlineData(nameof(ResultShape.Many), nameof(CollectionKind.Array))]
    [InlineData(nameof(ResultShape.Many), nameof(CollectionKind.IAsyncEnumerable))]
    public void Append_SqlServerEachShape_DocumentsTheCompletedTransaction(string shapeName, string collectionName) =>
        Write(
                SqlServerGetUser with
                {
                    Shape = Enum.Parse<ResultShape>(shapeName),
                    Collection = Enum.Parse<CollectionKind>(collectionName),
                }
            )
            .ShouldContain(CompletedTransactionDocumentation);

    // The refusal is SQL Server's alone, whose driver runs a command given a completed transaction outside any
    // transaction, so a PostgreSQL method neither checks nor documents it.
    [Theory]
    [InlineData(nameof(ResultShape.None), nameof(CollectionKind.Array))]
    [InlineData(nameof(ResultShape.RowCount), nameof(CollectionKind.Array))]
    [InlineData(nameof(ResultShape.One), nameof(CollectionKind.Array))]
    [InlineData(nameof(ResultShape.OneOptional), nameof(CollectionKind.Array))]
    [InlineData(nameof(ResultShape.Many), nameof(CollectionKind.Array))]
    [InlineData(nameof(ResultShape.Many), nameof(CollectionKind.IAsyncEnumerable))]
    public void Append_PostgresEachShape_DoesNotRefuseACompletedTransaction(string shapeName, string collectionName)
    {
        var text = Write(
            GetUser with
            {
                Shape = Enum.Parse<ResultShape>(shapeName),
                Collection = Enum.Parse<CollectionKind>(collectionName),
            }
        );

        text.ShouldNotContain("transaction.Connection");
        text.ShouldNotContain("global::System.InvalidOperationException");
    }

    // After the last row the iterator reads the later results inside its try, so that the move that ends the loop
    // throws an error a later statement raises; PostgreSQL's has no later result.
    [Fact]
    public void Append_SqlServerStreams_DrainsAfterTheReadLoop()
    {
        Write(SqlServerStream)
            .ShouldContain(
                "                    atRow = false;\n"
                    + "                }\n"
                    + "\n"
                    + CheckedDrain("                ")
                    + "            }\n"
                    + "            finally\n"
            );
        Write(Stream).ShouldNotContain("NextResultAsync");
    }

    // A loop left at a row, by a break, a throw in its body or a disposal, disposes the iterator at its yield, and the
    // finally reads the later results then, so that an error the rest of the batch raises is thrown.  It reads them
    // without the token, as the reader's disposal would, so a token the caller cancelled neither throws nor cancels the
    // command.
    [Fact]
    public void Append_SqlServerStreams_DrainsInAFinallyWhenLeftAtARow()
    {
        var text = Write(SqlServerStream);

        text.ShouldContain(
            "                    atRow = true;\n"
                + "                    yield return row;\n"
                + "                    atRow = false;\n"
        );
        text.ShouldContain(
            "            finally\n"
                + "            {\n"
                + "                if (atRow)\n"
                + "                {\n"
                + CheckedDrain("                    ", "global::System.Threading.CancellationToken.None")
                + "                }\n"
                + "            }\n"
        );
        Write(Stream).ShouldNotContain("atRow");
    }

    // C# allows no catch on a try that holds a yield return, so the iterator builds each row in a try of its own, whose
    // catch disposes the reader and, when the transaction is gone, throws the exception that says so in place of the
    // iterator's own.  The row is built before the flag is set, so an exception of the iterator's own, from a read, a
    // check or a converter, reads no later result in the finally.
    [Fact]
    public void Append_SqlServerStreams_ChecksTheTransactionWhenARowFails() =>
        Write(SqlServerStream with { Output = VectorOutput(isNullable: false) })
            .ShouldContain(
                "                    }\n"
                    + DatabaseErrorCheck("                    ")
                    + "\n"
                    + "                    if (!hasRow)\n"
                    + "                    {\n"
                    + "                        break;\n"
                    + "                    }\n"
                    + "\n"
                    + "                    global::App.GetUserDto row;\n"
                    + "                    try\n"
                    + "                    {\n"
                    + "                        var value1 = reader.GetFieldValue<"
                    + Vector
                    + ">(1);\n"
                    + "                        if (value1.IsNull)\n"
                    + "                        {\n"
                    + "                            throw new global::System.InvalidCastException("
                    + "\"Column 'embedding' is null.\");\n"
                    + "                        }\n"
                    + "\n"
                    + "                        row = new global::App.GetUserDto("
                    + "reader.GetFieldValue<int>(0), value1);\n"
                    + "                    }\n"
                    + TransactionCheck("                    ")
                    + "\n"
                    + "                    atRow = true;\n"
            );

    // An engine that drains its later results but needs neither the rollback check nor the drain when a loop is left
    // at a row, as no engine does yet, yields each row as it builds it and drains after the loop.
    [Fact]
    public void Append_StreamsDrainingLaterResultsAlone_DrainsAfterTheLoopWithoutTrackingTheRow()
    {
        var text = WriteWith(Stream, ExecutionCapabilities.DrainsLaterResults);

        text.ShouldNotContain("TransactionRolledBackException");
        text.ShouldNotContain(CompletedTransactionDocumentation);

        text.ShouldContain("                yield return new global::App.GetUserDto(");
        text.ShouldContain(");\n            }\n\n" + Drain("            ") + "        }\n        finally\n");
        text.ShouldNotContain("atRow");
        text.ShouldNotContain("catch (");
        ShouldBalanceItsBraces(text);
    }

    // An engine that checks for a rollback at its read alone builds each row in a try whose catch checks, and yields it
    // after, with no flag and no drain.
    [Fact]
    public void Append_StreamsCheckingRollbackAlone_CatchesAroundEachRowWithoutTrackingIt()
    {
        var text = WriteWith(Stream, ExecutionCapabilities.ChecksRollbackAtRead);

        text.ShouldContain("/// <exception cref=\"T:SqlSource.TransactionRolledBackException\">");
        text.ShouldNotContain(CompletedTransactionDocumentation);

        text.ShouldContain(
            "                global::App.GetUserDto row;\n"
                + "                try\n"
                + "                {\n"
                + "                    row = new global::App.GetUserDto("
        );
        text.ShouldContain(TransactionCheck("                ") + "\n" + "                yield return row;\n");
        text.ShouldNotContain("atRow");
        text.ShouldNotContain("NextResultAsync");
        ShouldBalanceItsBraces(text);
    }

    // An engine that drains only when a loop is left at a row tracks the row, built into a local with no catch, and
    // drains in the finally alone.
    [Fact]
    public void Append_StreamsDrainingWhenLeftAtARowAlone_TracksTheRowWithoutACatch()
    {
        var text = WriteWith(Stream, ExecutionCapabilities.DrainsWhenLeftAtARow);

        text.ShouldNotContain("TransactionRolledBackException");
        text.ShouldNotContain(CompletedTransactionDocumentation);

        text.ShouldContain(
            "                    global::App.GetUserDto row;\n"
                + "                    row = new global::App.GetUserDto("
        );
        text.ShouldContain(
            "\n\n                    atRow = true;\n"
                + "                    yield return row;\n"
                + "                    atRow = false;\n"
                + "                }\n"
                + "            }\n"
                + "            finally\n"
                + "            {\n"
                + "                if (atRow)\n"
                + "                {\n"
                + Drain("                    ", "global::System.Threading.CancellationToken.None")
        );
        text.ShouldNotContain("catch (");
        text.ShouldNotContain("NextResultAsync(cancellationToken)");
        ShouldBalanceItsBraces(text);
    }

    // An engine that checks for a rollback after a database error alone has the read in a try whose one catch takes
    // the database's error, reads the rest of the batch, and reports a rollback that a later error caused; an
    // exception of the method's own is not caught.
    [Fact]
    public void Append_CheckingRollbackAfterDatabaseErrorAlone_CatchesTheDatabasesErrorAroundTheRows()
    {
        var text = WriteWith(GetUser, ExecutionCapabilities.ChecksRollbackAfterDatabaseError);

        text.ShouldContain(RolledBackAfterDatabaseErrorDocumentation);
        text.ShouldNotContain(CompletedTransactionDocumentation);

        text.ShouldContain("            return row;\n        }\n" + DatabaseErrorCheck("        ") + "    }\n");
        text.ShouldNotContain("is not (global::System.Data.Common.DbException");
        ShouldBalanceItsBraces(text);
    }

    // A token named as the flag of a later error renames the flag, which no argument may hide.
    [Fact]
    public void Append_SqlServerTokenNamedRaisedLater_RenamesTheFlag() =>
        Write(
                SqlServerGetUser with
                {
                    Shape = ResultShape.One,
                    Segments = TestSidecars.Of(TestModels.Literal("SELECT 1 FROM "), Token("raisedLater")),
                }
            )
            .ShouldContain(DatabaseErrorCheck("        ", raisedLater: "raisedLater1"));

    // An engine that refuses a completed transaction alone refuses it, and documents that exception and no other of
    // the capabilities'.
    [Fact]
    public void Append_RefusingCompletedTransactionAlone_DocumentsOnlyThatException()
    {
        var text = WriteWith(GetUser, ExecutionCapabilities.RefusesCompletedTransaction);

        text.ShouldContain(CompletedTransactionDocumentation);
        text.ShouldContain("if (transaction is not null && transaction.Connection is null)\n");
        text.ShouldNotContain("TransactionRolledBackException");
        text.ShouldNotContain("NextResultAsync");
    }

    // The writer given every flag writes what SQL Server's capabilities write.
    [Fact]
    public void Append_EveryCapability_IsTheSqlServerMethod()
    {
        var all =
            ExecutionCapabilities.RefusesCompletedTransaction
            | ExecutionCapabilities.DrainsLaterResults
            | ExecutionCapabilities.ChecksRollbackAtRead
            | ExecutionCapabilities.DrainsWhenLeftAtARow
            | ExecutionCapabilities.ChecksRollbackAfterDatabaseError;

        WriteWith(SqlServerStream with { Engine = DatabaseEngine.PostgreSql }, all).ShouldBe(Write(SqlServerStream));
    }

    // A token named as the flag renames the flag, which no argument may hide.
    [Fact]
    public void Append_SqlServerStreamsTokenNamedAtRow_RenamesTheFlag()
    {
        var text = Write(
            SqlServerStream with
            {
                Segments = TestSidecars.Of(TestModels.Literal("SELECT 1 FROM "), Token("atRow")),
            }
        );

        text.ShouldContain("var atRow1 = false;\n");
        text.ShouldContain("if (atRow1)\n");
    }

    // C# allows no catch on a try that holds a yield return, so an engine that checks for a rollback after a database
    // error alone reads each row in a try of its own, whose catch takes the database's error, and leaves the loop when
    // the read finds no row; the row is yielded as it is built, with no flag and no catch of the method's own.
    [Fact]
    public void Append_StreamsCheckingRollbackAfterDatabaseErrorAlone_ReadsEachRowInATry()
    {
        var text = WriteWith(Stream, ExecutionCapabilities.ChecksRollbackAfterDatabaseError);

        text.ShouldContain(RolledBackAfterDatabaseErrorDocumentation);
        text.ShouldNotContain(CompletedTransactionDocumentation);

        text.ShouldContain(CheckedRead("            ") + "                yield return new global::App.GetUserDto(");
        text.ShouldNotContain("atRow");
        text.ShouldNotContain("is not (global::System.Data.Common.DbException");
        text.ShouldNotContain("NextResultAsync(cancellationToken)");
        ShouldBalanceItsBraces(text);
    }

    // A token named as the local of a read renames the local, which no argument may hide.
    [Fact]
    public void Append_SqlServerStreamsTokenNamedHasRow_RenamesTheLocal() =>
        Write(
                SqlServerStream with
                {
                    Segments = TestSidecars.Of(TestModels.Literal("SELECT 1 FROM "), Token("hasRow")),
                }
            )
            .ShouldContain(CheckedRead("                ", hasRow: "hasRow1"));

    // The loop that reads the results after the rows, at an indent, with the method's token unless another is given.
    private static string Drain(string indent, string token = "cancellationToken") =>
        indent
        + "while (await reader.NextResultAsync("
        + token
        + ").ConfigureAwait(false))\n"
        + indent
        + "{\n"
        + indent
        + "}\n";

    // The catch of a SQL Server method that reads rows, at an indent, with the exception's name unless another is
    // given.
    private static string TransactionCheck(string indent, string exception = "exception") =>
        indent
        + "catch (global::System.Exception "
        + exception
        + ") when (transaction is not null && "
        + exception
        + " is not (global::System.Data.Common.DbException or global::System.OperationCanceledException))\n"
        + indent
        + "{\n"
        + indent
        + "    await reader.DisposeAsync().ConfigureAwait(false);\n"
        + indent
        + "    if (transaction.Connection is null)\n"
        + indent
        + "    {\n"
        + indent
        + "        throw new global::SqlSource.TransactionRolledBackException(\"GetUser\", "
        + exception
        + ");\n"
        + indent
        + "    }\n"
        + "\n"
        + indent
        + "    throw;\n"
        + indent
        + "}\n";

    // The start of the loop of a stream of GetUser that checks after a database error, at the loop's indent, up to the
    // blank line before the row: the read in a try of its own, whose catch takes the database's error, and the exit
    // when it finds no row, with the name of the read's local unless another is given.
    private static string CheckedRead(string indent, string hasRow = "hasRow") =>
        indent
        + "while (true)\n"
        + indent
        + "{\n"
        + indent
        + "    bool "
        + hasRow
        + ";\n"
        + indent
        + "    try\n"
        + indent
        + "    {\n"
        + indent
        + "        "
        + hasRow
        + " = await reader.ReadAsync(cancellationToken).ConfigureAwait(false);\n"
        + indent
        + "    }\n"
        + DatabaseErrorCheck(indent + "    ")
        + "\n"
        + indent
        + "    if (!"
        + hasRow
        + ")\n"
        + indent
        + "    {\n"
        + indent
        + "        break;\n"
        + indent
        + "    }\n"
        + "\n";

    // The drain of a stream of GetUser that checks after a database error, at an indent, in a try whose catch takes the
    // database's error, with the method's token unless another is given.
    private static string CheckedDrain(string indent, string token = "cancellationToken") =>
        indent + "try\n" + indent + "{\n" + Drain(indent + "    ", token) + indent + "}\n" + DatabaseErrorCheck(indent);

    // The catch of a database's error by a SQL Server method of GetUser that reads rows, buffered or streamed,
    // at an indent, with the names of the exception and of the flag unless others are given.
    private static string DatabaseErrorCheck(
        string indent,
        string exception = "exception",
        string raisedLater = "raisedLater"
    ) =>
        indent
        + "catch (global::System.Data.Common.DbException "
        + exception
        + ") when (transaction is not null)\n"
        + indent
        + "{\n"
        + indent
        + "    var "
        + raisedLater
        + " = false;\n"
        + indent
        + "    try\n"
        + indent
        + "    {\n"
        + Drain(indent + "        ", "global::System.Threading.CancellationToken.None")
        + indent
        + "    }\n"
        + indent
        + "    catch (global::System.Data.Common.DbException)\n"
        + indent
        + "    {\n"
        + indent
        + "        "
        + raisedLater
        + " = true;\n"
        + indent
        + "    }\n"
        + indent
        + "    catch (global::System.Exception)\n"
        + indent
        + "    {\n"
        + indent
        + "    }\n"
        + "\n"
        + indent
        + "    await reader.DisposeAsync().ConfigureAwait(false);\n"
        + indent
        + "    if ("
        + raisedLater
        + " && transaction.Connection is null)\n"
        + indent
        + "    {\n"
        + indent
        + "        throw new global::SqlSource.TransactionRolledBackException(\"GetUser\", "
        + exception
        + ");\n"
        + indent
        + "    }\n"
        + "\n"
        + indent
        + "    throw;\n"
        + indent
        + "}\n";

    // Every flag that the rules give a method of an engine is one the writer has a body for, for every shape, a
    // stream and a collection method of each transaction mode: writing it throws nothing.
    [Theory]
    [InlineData(nameof(DatabaseEngine.PostgreSql))]
    [InlineData(nameof(DatabaseEngine.SqlServer))]
    public void Append_EveryFlagOfTheRules_IsWrittenWithoutAThrow(string engineName)
    {
        var engine = Enum.Parse<DatabaseEngine>(engineName);
        foreach (var method in MethodsOf(engine))
        {
            var capabilities = ExecutionCapabilityRules.Of(method);

            _ = Should.NotThrow(() => WriteWith(method, capabilities));
        }
    }

    // Each engine's methods cover every shape, a stream, and a collection method on and off a transaction of its own.
    private static QueryMethod[] MethodsOf(DatabaseEngine engine)
    {
        var shapes = Enum.GetValues<ResultShape>();
        var methods = new List<QueryMethod>();
        foreach (var shape in shapes)
        {
            var collection = shape is ResultShape.Many ? CollectionKind.List : CollectionKind.Array;
            var single = GetUser with { Engine = engine, Shape = shape, Collection = collection };
            methods.Add(single);
            foreach (var mode in new[] { TransactionMode.Off, TransactionMode.On, TransactionMode.Serializable })
            {
                methods.Add(single with { Batch = new BatchCall(mode) });
            }
        }

        methods.Add(
            GetUser with
            {
                Engine = engine,
                Shape = ResultShape.Many,
                Collection = CollectionKind.IAsyncEnumerable,
            }
        );
        return [.. methods];
    }

    // The search for the failed command is Npgsql's: a SQL Server method never has the flag.
    [Fact]
    public void AppendFailedCommandSearch_SqlServerCollectionMethod_Throws()
    {
        var method = GetUser with { Engine = DatabaseEngine.SqlServer, Batch = new BatchCall(TransactionMode.On) };
        var context = ContextOf(method, ExecutionCapabilities.FindsFailedItemByCompletion);

        var exception = Should.Throw<InvalidOperationException>(() =>
            ExecutionCapabilityWriter.AppendFailedCommandSearch(in context, string.Empty)
        );

        exception.Message.ShouldBe("FindsFailedItemByCompletion is never given to a method of SqlServer.");
    }

    // Unit 3-4 writes the search for the failed command of MySQL and MariaDB.
    [Theory]
    [InlineData((int)DatabaseEngine.MySql)]
    [InlineData((int)DatabaseEngine.MariaDb)]
    public void AppendFailedCommandSearch_StubbedEngine_ThrowsNamingUnit3To4(int engine)
    {
        var method = GetUser with { Engine = (DatabaseEngine)engine, Batch = new BatchCall(TransactionMode.On) };
        var context = ContextOf(method, ExecutionCapabilities.FindsFailedItemByCompletion);

        Should
            .Throw<NotSupportedException>(() =>
                ExecutionCapabilityWriter.AppendFailedCommandSearch(in context, string.Empty)
            )
            .Message.ShouldContain("unit 3-4 ");
    }

    // Unit 3-3 writes the read and the restore of the session's isolation level of MySQL and MariaDB.
    [Theory]
    [InlineData((int)DatabaseEngine.MySql)]
    [InlineData((int)DatabaseEngine.MariaDb)]
    public void AppendIsolationLevelReadAndRestore_StubbedEngine_ThrowNamingUnit3To3(int engine)
    {
        var method = GetUser with { Engine = (DatabaseEngine)engine, Batch = new BatchCall(TransactionMode.On) };
        var context = ContextOf(method, ExecutionCapabilities.RestoresSessionIsolation);

        Should
            .Throw<NotSupportedException>(() =>
                ExecutionCapabilityWriter.AppendIsolationLevelRead(in context, string.Empty)
            )
            .Message.ShouldContain("unit 3-3 ");
        Should
            .Throw<NotSupportedException>(() =>
                ExecutionCapabilityWriter.AppendIsolationLevelRestore(in context, string.Empty)
            )
            .Message.ShouldContain("unit 3-3 ");
    }

    // The session's isolation level is read and set back in T-SQL: a PostgreSQL method never has the flag.
    [Fact]
    public void AppendIsolationLevelRead_PostgreSqlCollectionMethod_Throws()
    {
        var method = GetUser with { Batch = new BatchCall(TransactionMode.On) };
        var context = ContextOf(method, ExecutionCapabilities.RestoresSessionIsolation);

        var exception = Should.Throw<InvalidOperationException>(() =>
            ExecutionCapabilityWriter.AppendIsolationLevelRead(in context, string.Empty)
        );

        exception.Message.ShouldBe("RestoresSessionIsolation is never given to a method of PostgreSql.");
    }

    [Fact]
    public void AppendIsolationLevelRestore_PostgreSqlCollectionMethod_Throws()
    {
        var method = GetUser with { Batch = new BatchCall(TransactionMode.On) };
        var context = ContextOf(method, ExecutionCapabilities.RestoresSessionIsolation);

        _ = Should.Throw<InvalidOperationException>(() =>
            ExecutionCapabilityWriter.AppendIsolationLevelRestore(in context, string.Empty)
        );
    }

    private static string WriteWith(QueryMethod method, ExecutionCapabilities capabilities)
    {
        var builder = new StringBuilder();
        QueryMethodWriter.Append(builder, string.Empty, method, capabilities);
        return builder.ToString();
    }
}
