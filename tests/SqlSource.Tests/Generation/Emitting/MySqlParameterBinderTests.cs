using System.Text;
using Shouldly;
using SqlSource.Generation.Emitting;
using SqlSource.Generation.Methods;
using SqlSource.Generation.Models;
using SqlSource.Settings;
using SqlSource.Testing.Snapshot;
using Xunit;

namespace SqlSource.Tests.Generation.Emitting;

// MySQL and MariaDB bind by value alone, through the command's CreateParameter(), and name no type of MySqlConnector:
// the binding is the same text for a described type as for none.
public sealed class MySqlParameterBinderTests
{
    // A converter of a value type to a long.
    private static readonly Conversion ToLong = new("global::App.Ids.ToLong", "long", true, false, null, false);

    [Theory]
    [InlineData((int)DatabaseEngine.MySql)]
    [InlineData((int)DatabaseEngine.MariaDb)]
    public void Append_Int_SendsTheValue(int engine) =>
        Write(
                (DatabaseEngine)engine,
                new MethodParameter("user_id", "UserId", "int", true, false, Described: TestSidecars.MySql())
            )
            .ShouldBe(
                """
                    var p0 = command.CreateParameter();
                    p0.ParameterName = "user_id";
                    p0.Value = parameters.UserId;
                    command.Parameters.Add(p0);

                """
            );

    [Theory]
    [InlineData((int)DatabaseEngine.MySql)]
    [InlineData((int)DatabaseEngine.MariaDb)]
    public void Append_NullableInt_SendsDbNullForNull(int engine) =>
        Write(
                (DatabaseEngine)engine,
                new MethodParameter("user_id", "UserId", "int", true, true, Described: TestSidecars.MySql())
            )
            .ShouldBe(
                """
                    var p0 = command.CreateParameter();
                    p0.ParameterName = "user_id";
                    p0.Value = (object?)parameters.UserId ?? global::System.DBNull.Value;
                    command.Parameters.Add(p0);

                """
            );

    [Theory]
    [InlineData((int)DatabaseEngine.MySql)]
    [InlineData((int)DatabaseEngine.MariaDb)]
    public void Append_String_SendsDbNullForNull(int engine) =>
        Write(
                (DatabaseEngine)engine,
                new MethodParameter(
                    "name",
                    "Name",
                    "string",
                    false,
                    false,
                    Described: TestSidecars.MySql("varchar(100)", length: 100)
                )
            )
            .ShouldBe(
                """
                    var p0 = command.CreateParameter();
                    p0.ParameterName = "name";
                    p0.Value = (object?)parameters.Name ?? global::System.DBNull.Value;
                    command.Parameters.Add(p0);

                """
            );

    [Theory]
    [InlineData((int)DatabaseEngine.MySql)]
    [InlineData((int)DatabaseEngine.MariaDb)]
    public void Append_ConvertedValue_SendsTheConvertersResult(int engine) =>
        Write(
                (DatabaseEngine)engine,
                new MethodParameter(
                    "id",
                    "Id",
                    "global::App.Id",
                    true,
                    false,
                    ToLong,
                    Described: TestSidecars.MySql("bigint")
                )
            )
            .ShouldBe(
                """
                    var p0 = command.CreateParameter();
                    p0.ParameterName = "id";
                    p0.Value = global::App.Ids.ToLong(parameters.Id);
                    command.Parameters.Add(p0);

                """
            );

    // The list's null test is a parameter of the list's own name, without its @, that the SQL's IS NULL reads.
    [Theory]
    [InlineData((int)DatabaseEngine.MySql)]
    [InlineData((int)DatabaseEngine.MariaDb)]
    public void AppendNullTest_List_BindsDbNullForANullListAndTrueOtherwise(int engine) =>
        WriteNullTest((DatabaseEngine)engine)
            .ShouldBe(
                """
                    var p0 = command.CreateParameter();
                    p0.ParameterName = "ids";
                    p0.Value = parameters.Ids is null ? global::System.DBNull.Value : true;
                    command.Parameters.Add(p0);

                """
            );

    [Theory]
    [InlineData((int)DatabaseEngine.MySql)]
    [InlineData((int)DatabaseEngine.MariaDb)]
    public void Append_EachKind_NamesNoTypeOfTheDriver(int engine)
    {
        var family = (DatabaseEngine)engine;
        string[] texts =
        [
            Write(family, new MethodParameter("a", "A", "int", true, false)),
            Write(family, new MethodParameter("b", "B", "int", true, true)),
            Write(family, new MethodParameter("c", "C", "string", false, true)),
            Write(family, new MethodParameter("d", "D", "global::App.Id", true, true, ToLong)),
            WriteNullTest(family),
        ];

        foreach (var text in texts)
        {
            text.ShouldNotContain("MySqlConnector");
        }
    }

    private static string Write(DatabaseEngine engine, MethodParameter bound)
    {
        var builder = new StringBuilder();
        ParameterBinder.For(engine).Append(ContextOf(builder), bound);
        return builder.ToString();
    }

    private static string WriteNullTest(DatabaseEngine engine)
    {
        var builder = new StringBuilder();
        ParameterBinder
            .For(engine)
            .AppendNullTest(
                ContextOf(builder),
                new MethodParameter("ids", "Ids", "int", true, false, Sequence: ParameterSequence.List)
            );
        return builder.ToString();
    }

    private static BindingContext ContextOf(StringBuilder builder) =>
        new(builder, "    ", "command", "p0", "parameters", new ConversionNames("value", "e1", "i1"));
}
