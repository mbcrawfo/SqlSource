using Shouldly;
using SqlSource.Generation.Emitting.QueryMethods;
using SqlSource.Generation.Emitting.QueryMethods.Lists;
using SqlSource.Settings;
using Xunit;
using static SqlSource.Tests.Generation.Emitting.QueryMethods.QueryMethodCases;

namespace SqlSource.Tests.Generation.Emitting.QueryMethods.Lists;

public sealed class ListWriterTests
{
    // The most parameters each engine takes in one query, its name in the message of the limit, and the advice that
    // ends the message.  MySQL's and MariaDB's are the most a prepared statement takes, which unit 3-2 confirms.
    [Theory]
    [InlineData((int)DatabaseEngine.PostgreSql, 65535, "PostgreSQL", ", or send them as an array with = ANY")]
    [InlineData(
        (int)DatabaseEngine.SqlServer,
        2098,
        "SQL Server",
        ", or send them as one JSON array read with OPENJSON"
    )]
    [InlineData((int)DatabaseEngine.MySql, 65535, "MySQL", "")]
    [InlineData((int)DatabaseEngine.MariaDb, 65535, "MariaDB", "")]
    public void LimitOf_EachEngine_IsItsLimitNameAndAdvice(int engine, int parameters, string name, string advice)
    {
        var context = ContextOf(StreamIds with { Engine = (DatabaseEngine)engine }, ExecutionCapabilities.None);

        ListWriter.LimitOf(in context).ShouldBe(new ListWriter.EngineLimit(parameters, name, advice));
    }
}
