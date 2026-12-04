using Shouldly;
using SqlSource.Generation.Emitting.QueryMethods;
using SqlSource.Generation.Methods;
using SqlSource.Generation.Repositories;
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
            nullValueType: null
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
            nullValueType: null
        );

        locals.Connection.ShouldBe("connection1");
        locals.Transaction.ShouldBeEmpty();
    }

    // The engine says which type has a null of its own, and a not-null column read as it is read into a local.
    [Theory]
    [InlineData(RowReaderWriter.VectorType, true)]
    [InlineData(null, false)]
    public void Values_OfANotNullColumnReadAsTheNullValueType_HoldALocalOnlyWhenTheEngineGivesIt(
        string? nullValueType,
        bool hasLocal
    )
    {
        var locals = new QueryMethodLocals(
            new MethodArguments(input: null, tokens: [], streams: false, takesConnection: true),
            input: null,
            QueryMethodCases.VectorOutput(isNullable: false),
            streams: false,
            ExecutionCapabilities.None,
            source: null,
            nullValueType
        );

        locals.Values[0].ShouldBeNull();
        (locals.Values[1] is not null).ShouldBe(hasLocal);
    }

    [Fact]
    public void Values_OfANullableColumnReadAsTheNullValueType_HoldNoLocal()
    {
        var locals = new QueryMethodLocals(
            new MethodArguments(input: null, tokens: [], streams: false, takesConnection: true),
            input: null,
            QueryMethodCases.VectorOutput(isNullable: true),
            streams: false,
            ExecutionCapabilities.None,
            source: null,
            RowReaderWriter.VectorType
        );

        locals.Values[1].ShouldBeNull();
    }
}
