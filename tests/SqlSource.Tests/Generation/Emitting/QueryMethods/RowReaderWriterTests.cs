using Shouldly;
using SqlSource.Generation.Emitting.QueryMethods;
using SqlSource.Generation.Types;
using SqlSource.Settings;
using Xunit;

namespace SqlSource.Tests.Generation.Emitting.QueryMethods;

public sealed class RowReaderWriterTests
{
    // SqlClient gives DBNull.Value for object and an INullable's Null; Npgsql throws on a NULL of every type but
    // object.
    [Fact]
    public void NullValuesOf_SqlServer_IsDbNullAndSqlNull() =>
        RowReaderWriter.NullValuesOf(DatabaseEngine.SqlServer).ShouldBe(NullValues.DbNull | NullValues.SqlNull);

    [Fact]
    public void NullValuesOf_PostgreSql_IsDbNull() =>
        RowReaderWriter.NullValuesOf(DatabaseEngine.PostgreSql).ShouldBe(NullValues.DbNull);

    // Until unit 1-2 measures MySqlConnector's read of a NULL as object, the family checks for a DBNull.
    [Theory]
    [InlineData((int)DatabaseEngine.MySql)]
    [InlineData((int)DatabaseEngine.MariaDb)]
    public void NullValuesOf_MySqlFamily_IsDbNull(int engine) =>
        RowReaderWriter.NullValuesOf((DatabaseEngine)engine).ShouldBe(NullValues.DbNull);
}
