using System;
using System.Linq;
using System.Text;
using Shouldly;
using SqlSource.Generation.Emitting;
using SqlSource.Generation.Emitting.QueryMethods;
using SqlSource.Generation.Methods;
using SqlSource.Generation.Models;
using SqlSource.Generation.Types;
using SqlSource.Parsing.Tokens;
using SqlSource.Settings;
using SqlSource.Snapshot;
using SqlSource.Testing.Snapshot;

namespace SqlSource.Tests.Generation.Emitting.QueryMethods;

// The cases that the classes of the query method writer's tests share.
internal static class QueryMethodCases
{
    internal const string Vector = "global::Microsoft.Data.SqlTypes.SqlVector<float>";

    // The documentation of the exception of a rolled-back transaction by a method that checks after a database error.
    internal const string RolledBackAfterDatabaseErrorDocumentation =
        "/// <exception cref=\"T:SqlSource.TransactionRolledBackException\">"
        + "The query threw an exception of its own, or the database raised an error, its inner exception, and an error "
        + "that the rest of the query raised then rolled back the transaction.</exception>\n";

    // The type integer, as the entry of a parameter describes it.
    internal static readonly PostgresType Integer = TestSidecars.Postgres(bindName: "integer");

    // GetUser -> one-optional: one parameter, one token, a record of two columns.  The other tests of the methods'
    // emitting and planning derive their methods from it.
    internal static readonly QueryMethod GetUser = new(
        "GetUser",
        "GetUser",
        "The <c>GetUser</c> query from <c>Users.sql</c>.",
        ResultShape.OneOptional,
        CollectionKind.List,
        DatabaseEngine.PostgreSql,
        TestSidecars.Of(TestModels.Literal("SELECT id, name FROM users WHERE id = @id ORDER BY "), Token("orderBy")),
        true,
        true,
        true,
        new MethodInput(
            "global::App.GetUserParams",
            TestSidecars.Of(new MethodParameter("id", "Id", "int", true, false, Described: Integer))
        ),
        new MethodOutput(
            "global::App.GetUserDto",
            true,
            TestSidecars.Of(
                new MethodColumn("id", "Id", "int", false),
                new MethodColumn("name", "Name", "string", true)
            ),
            TestSidecars.Of(0, 1)
        ),
        TestModels.NameLocation("Users.sql")
    );

    // GetUser on SQL Server, without parameters, whose binding is SqlServerParameterBinderTests'.
    internal static readonly QueryMethod SqlServerGetUser = GetUser with
    {
        Engine = DatabaseEngine.SqlServer,
        Input = null,
    };

    // GetUser streaming its rows.
    internal static readonly QueryMethod Stream = GetUser with
    {
        Shape = ResultShape.Many,
        Collection = CollectionKind.IAsyncEnumerable,
    };

    // GetUser streaming its rows on SQL Server, without parameters.
    internal static readonly QueryMethod SqlServerStream = Stream with
    {
        Engine = DatabaseEngine.SqlServer,
        Input = null,
    };

    // StreamIds: GetUser streaming the accounts of a list of ids, IN @ids.
    internal static readonly QueryMethod StreamIds = Stream with
    {
        Segments = TestSidecars.Of(
            TestModels.Literal("SELECT id FROM accounts WHERE id IN "),
            new SqlSegment(SqlSegmentKind.List, "@ids")
        ),
        Input = new MethodInput(
            "global::App.StreamIdsParams",
            TestSidecars.Of(
                new MethodParameter(
                    "ids",
                    "Ids",
                    "int",
                    true,
                    false,
                    Described: Integer,
                    Sequence: ParameterSequence.List,
                    ExpansionPrefix: "ids_"
                )
            )
        ),
    };

    internal static MethodOutput VectorOutput(bool isNullable) =>
        GetUser.Output! with
        {
            Columns = TestSidecars.Of(
                new MethodColumn("id", "Id", "int", false),
                new MethodColumn("embedding", "Embedding", Vector, isNullable, NullValue: NullValues.SqlNull)
            ),
        };

    internal static SqlSegment Token(string name) => new(SqlSegmentKind.Token, name);

    // The refusal of a completed transaction by a SQL Server method of GetUser, at an indent.
    internal static string CompletedTransactionCheck(string indent) =>
        indent
        + "if (transaction is not null && transaction.Connection is null)\n"
        + indent
        + "{\n"
        + indent
        + "    throw new global::System.InvalidOperationException("
        + "\"The transaction given to the query 'GetUser' has completed; it is no longer usable.\");\n"
        + indent
        + "}\n";

    // No await, task, async call, ConfigureAwait or cancellation token, in any case.
    internal static void ShouldNotAwait(string text)
    {
        text.ShouldNotContain("async");
        text.ShouldNotContain("await");
        text.ShouldNotContain("Task");
        text.ShouldNotContain("ConfigureAwait");
        text.ShouldNotContain("cancellationToken");
    }

    internal static void ShouldBalanceItsBraces(string text) =>
        text.Count(static character => character == '{').ShouldBe(text.Count(static character => character == '}'));

    internal static string Write(QueryMethod method) => Write(method, default);

    internal static string Write(QueryMethod method, MethodHost host)
    {
        var builder = new StringBuilder();
        QueryMethodWriter.Append(builder, string.Empty, method with { Host = host });
        return builder.ToString();
    }

    // The method as SQL Server's reads of its columns write it, with none of its engine's other behaviours, which
    // are not what a test of the reading holds.
    internal static string WriteWithoutCapabilities(QueryMethod method)
    {
        var builder = new StringBuilder();
        QueryMethodWriter.Append(builder, string.Empty, method, ExecutionCapabilities.None);
        return builder.ToString();
    }

    // The context of a method that does not stream, for a test that calls one of the writers it is handed to.
    internal static QueryMethodContext ContextOf(QueryMethod method, ExecutionCapabilities capabilities)
    {
        var tokens = MethodWriter.GetTokens(method.Segments);
        var arguments = MethodArguments.Of(method, tokens);
        var locals = new QueryMethodLocals(
            arguments,
            method.Input,
            method.Output,
            streams: false,
            capabilities,
            source: null,
            givenNulls: NullValues.None,
            takesItems: method.Batch is not null
        );
        return new QueryMethodContext(
            new StringBuilder(),
            method,
            method.Host,
            tokens,
            MethodArguments.SpellTokens(tokens),
            arguments,
            locals,
            capabilities,
            streams: false,
            CallSpelling.For(method.Synchrony)
        );
    }

    // A method on the type, of the visibility.
    internal static MethodHost OnType(string visibilityName) =>
        new(Enum.Parse<Visibility>(visibilityName), MemberLocation.Class, null);
}
