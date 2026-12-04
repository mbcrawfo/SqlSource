using Shouldly;
using SqlSource.Generation.Emitting.QueryMethods;
using SqlSource.Settings;
using Xunit;

namespace SqlSource.Tests.Generation.Emitting.QueryMethods;

public sealed class RowReaderWriterTests
{
    // SqlClient gives SqlVector<float>.Null for a NULL, the one type the method checks; PostgreSQL has none checked.
    [Fact]
    public void NullValueTypeOf_SqlServer_IsTheVector() =>
        RowReaderWriter.NullValueTypeOf(DatabaseEngine.SqlServer).ShouldBe(RowReaderWriter.VectorType);

    [Fact]
    public void NullValueTypeOf_PostgreSql_IsNull() =>
        RowReaderWriter.NullValueTypeOf(DatabaseEngine.PostgreSql).ShouldBeNull();

    // MySqlConnector throws on a NULL for every type it reads but object, so neither engine has one checked.
    [Theory]
    [InlineData((int)DatabaseEngine.MySql)]
    [InlineData((int)DatabaseEngine.MariaDb)]
    public void NullValueTypeOf_MySqlFamily_IsNull(int engine) =>
        RowReaderWriter.NullValueTypeOf((DatabaseEngine)engine).ShouldBeNull();
}
