using Shouldly;
using SqlSource.Generation.Emitting.QueryMethods;
using SqlSource.Generation.Methods;
using SqlSource.Generation.Repositories;
using SqlSource.Generation.Types;
using SqlSource.Testing.Snapshot;
using Xunit;

namespace SqlSource.Tests.Generation.Emitting.QueryMethods;

public sealed class QueryMethodLocalsTests
{
    [Fact]
    public void ConnectionAndTransaction_OfTheLocals_AreTheArguments()
    {
        var locals = new QueryMethodLocals(
            new MethodArguments(input: null, tokens: [], streams: false, takesConnection: true),
            input: null,
            output: null,
            streams: false,
            ExecutionCapabilities.None,
            source: null,
            NullValues.None
        );

        locals.Connection.ShouldBe("connection");
        locals.Transaction.ShouldBe("transaction");
    }

    // A repository's method gets its connection into a local of its own, which takes no name that its arguments or
    // the parameter its source is reached through have, and it has no transaction.
    [Fact]
    public void Connection_OfARepository_IsALocalThatNoArgumentOrSourceHas()
    {
        var locals = new QueryMethodLocals(
            new MethodArguments(input: null, tokens: [], streams: false, takesConnection: false),
            input: null,
            output: null,
            streams: false,
            ExecutionCapabilities.None,
            TestModels.Source(
                member: CandidateMember.Parameter,
                name: "connection",
                access: "connection",
                leadingName: "connection"
            ),
            NullValues.None
        );

        locals.Connection.ShouldBe("connection1");
        locals.Transaction.ShouldBeEmpty();
    }

    [Fact]
    public void Values_NotNullColumnOfAGivenNull_TakesALocal() =>
        ValuesOf(NullValues.DbNull | NullValues.SqlNull, isNullable: false, NullValues.DbNull)
            .ShouldBe([null, "value1"]);

    // Npgsql gives no SqlNull, so a column read as an INullable type needs no check.
    [Fact]
    public void Values_NotNullColumnOfANullNotGiven_TakesNone() =>
        ValuesOf(NullValues.DbNull, isNullable: false, NullValues.SqlNull).ShouldBe([null, null]);

    [Fact]
    public void Values_NullableColumn_TakesNone() =>
        ValuesOf(NullValues.DbNull, isNullable: true, NullValues.DbNull).ShouldBe([null, null]);

    // The values of an output of an id and a column of the null given, for an engine that gives these nulls.
    private static string?[] ValuesOf(NullValues given, bool isNullable, NullValues column) =>
        new QueryMethodLocals(
            new MethodArguments(input: null, tokens: [], streams: false, takesConnection: true),
            input: null,
            QueryMethodCases.GetUser.Output! with
            {
                Columns = TestSidecars.Of(
                    new MethodColumn("id", "Id", "int", false),
                    new MethodColumn("value", "Value", "object", isNullable, NullValue: column)
                ),
            },
            streams: false,
            ExecutionCapabilities.None,
            source: null,
            given
        ).Values;
}
