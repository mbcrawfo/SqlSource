using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using SqlSource.Parsing;
using SqlSource.Snapshot;
using SqlSource.Tool;
using SqlSource.Tool.Describing.Describers;
using SqlSource.Tool.Describing.MySql;
using Xunit;

namespace SqlSource.DatabaseTests.MySqlFamily.Describer;

// The describe against a real server of either engine: the columns of each type the describer reads, a parameter with
// no declaration, which one engine types and the other does not, a column computed from a parameter and a row of a
// table value constructor that holds one, which neither types from the value sent, a whole item of such a row, which
// has no context, and a text of two statements, which runs nothing.
[Collection(UsesFamily.Name)]
public sealed class DescribeTests(FamilyDatabases server)
{
    private const string Query = "Described";

    // Each column of the two tables, by its name, with the type it is described as and whether it is nullable: every
    // column of integer_values but its key is nullable.
    public static TheoryData<string, string[]> Tables =>
        new()
        {
            {
                "accounts",
                [
                    "id int not null",
                    "name varchar(100) not null",
                    "nickname varchar(50) null",
                    "country char(2) not null",
                    "notes text null",
                ]
            },
            {
                "integer_values",
                [
                    "id int not null",
                    "tinyint_value tinyint null",
                    "tinyint_unsigned tinyint unsigned null",
                    "smallint_value smallint null",
                    "smallint_unsigned smallint unsigned null",
                    "mediumint_value mediumint null",
                    "mediumint_unsigned mediumint unsigned null",
                    "int_value int null",
                    "int_unsigned int unsigned null",
                    "bigint_value bigint null",
                    "bigint_unsigned bigint unsigned null",
                ]
            },
        };

    [Theory]
    [MemberData(nameof(Tables))]
    public async Task DescribeAsync_EveryTypeOfTheTable_ReadsItsTypeAndNullability(string table, string[] columns)
    {
        var described = await DescribeAsync($"SELECT * FROM {table}");

        var value = described.Value.ShouldNotBeNull(described.Failure?.Descriptor.Id);
        value.ResultKind.ShouldBe(SidecarResultKind.Rows);
        value
            .Columns.ShouldNotBeNull()
            .Select(static column =>
                $"{column.Name} {column.Type.ShouldBeOfType<MySqlType>().Name} "
                + (column.Nullable == true ? "null" : "not null")
            )
            .ShouldBe(columns);
    }

    // MySQL types a marker compared with an INT column as BIGINT; MariaDB gives every marker the type NULL, so the
    // parameter has no type and must be declared.
    [Fact]
    public async Task DescribeAsync_UndeclaredParameter_IsTypedOrRefusedByTheEngine()
    {
        var described = await DescribeAsync("SELECT id FROM accounts WHERE id = @id", Undeclared("id"));

        if (FamilyDatabases.TypesUndeclaredParameters)
        {
            var parameter = described
                .Value.ShouldNotBeNull(described.Failure?.Descriptor.Id)
                .Parameters.ShouldHaveSingleItem();
            parameter.Name.ShouldBe("id");
            parameter.Type.ShouldBeOfType<MySqlType>().Name.ShouldBe("bigint");
            parameter.TypeSource.ShouldBe(SidecarValues.TypeSource.Inferred);
        }
        else
        {
            ShouldBeRefused(described, "SQLSRC226", DescribeStep.DescribeParameters);
        }
    }

    // The server types the column from the marker and not from the value sent, so the describer refuses it whatever
    // the declaration; the prepare gives the column the wire type with which MySqlFamilyDescribeTests of the
    // tool's unit tests answers it for the engine, which this keeps true.
    [Fact]
    public async Task DescribeAsync_ColumnComputedFromAParameter_IsRefused()
    {
        const string Sql = "SELECT id * @factor AS scaled FROM integer_values";

        var described = await DescribeAsync(Sql, Declared("factor", "int"));

        ShouldBeRefused(described, "SQLSRC226", DescribeStep.DescribeColumns);
        await using var session = await Sessions.OpenSessionAsync(server.ConnectionString);
        var answer = await session.PrepareAsync(
            Query,
            new MySqlFamilyPrepareRequest(Sql, ["factor"]),
            TestContext.Current.CancellationToken
        );
        answer.Error.ShouldBeNull();
        answer.Columns.ShouldNotBeNull().ShouldHaveSingleItem().Type.ShouldBe(FamilyDatabases.ScaledWireType);
    }

    // A table value constructor's row is a select list: the server types its column from the marker too, a VARCHAR on
    // MySQL where the value sent gives a BIGINT, so the parameter is refused there as well.
    [Fact]
    public async Task DescribeAsync_ParameterInARowOfAConstructor_IsRefused()
    {
        var described = await DescribeAsync(FamilyDatabases.UnionWithAConstructor, Declared("p", "int"));

        ShouldBeRefused(described, "SQLSRC226", DescribeStep.DescribeColumns);
    }

    // A whole item of a constructor's row has no context: MySQL types it with its filler, and MariaDB with NULL, so a
    // parameter with no other use is refused for its type, though the INSERT's column takes it.
    [Fact]
    public async Task DescribeAsync_UndeclaredItemOfARowOfAConstructor_IsRefused()
    {
        var described = await DescribeAsync(FamilyDatabases.InsertFromAConstructor, Undeclared("p"));

        ShouldBeRefused(described, "SQLSRC226", DescribeStep.DescribeParameters);
    }

    // The same parameter outside the select list types no column, and is described.
    [Fact]
    public async Task DescribeAsync_ParameterInAWhere_IsDescribed()
    {
        var described = await DescribeAsync(
            "SELECT id FROM integer_values WHERE id = @factor",
            Declared("factor", "int")
        );

        var value = described.Value.ShouldNotBeNull(described.Failure?.Descriptor.Id);
        value.ResultKind.ShouldBe(SidecarResultKind.Rows);
        var parameter = value.Parameters.ShouldHaveSingleItem();
        parameter.Type.ShouldBeOfType<MySqlType>().Name.ShouldBe("int");
        parameter.TypeSource.ShouldBe(SidecarValues.TypeSource.Declared);
    }

    // The driver splits the text and prepares each statement, which runs neither: the canary holds no row after it.
    [Fact]
    public async Task DescribeAsync_TwoStatements_IsRefusedAndRunsNothing()
    {
        var described = await DescribeAsync("INSERT INTO victim (id) VALUES (1); SELECT id FROM victim");

        ShouldBeRefused(described, "SQLSRC230", DescribeStep.DescribeColumns);
        Convert
            .ToInt64(await server.ScalarAsync("SELECT COUNT(*) FROM victim"), CultureInfo.InvariantCulture)
            .ShouldBe(0);
    }

    private static SqlQueryParameter Undeclared(string name) => new(name, null, null, false);

    private static SqlQueryParameter Declared(string name, string type) => new(name, type, null, true);

    private static void ShouldBeRefused(
        Outcome<QueryDescription, DescribeFailure> described,
        string id,
        DescribeStep step
    )
    {
        described.Value.ShouldBeNull();
        var failure = described.Failure.ShouldNotBeNull();
        failure.Descriptor.Id.ShouldBe(id);
        failure.Step.ShouldBe(step);
    }

    // The describe of the text, with its parameters, through a session of the fixture's dialect.
    private async Task<Outcome<QueryDescription, DescribeFailure>> DescribeAsync(
        string sql,
        params SqlQueryParameter[] parameters
    )
    {
        await using var session = await Sessions.OpenSessionAsync(server.ConnectionString);
        return await session.DescribeAsync(
            new DescribeRequest(
                Query,
                sql,
                new EquatableArray<SqlQueryParameter>([.. parameters]),
                FamilyDatabases.Dialect
            ),
            TestContext.Current.CancellationToken
        );
    }
}
