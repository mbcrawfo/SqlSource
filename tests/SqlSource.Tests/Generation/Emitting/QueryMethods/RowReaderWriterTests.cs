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
}
