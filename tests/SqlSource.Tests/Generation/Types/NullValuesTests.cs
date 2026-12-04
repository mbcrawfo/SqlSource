using Shouldly;
using SqlSource.Generation.Types;
using Xunit;

namespace SqlSource.Tests.Generation.Types;

public sealed class NullValuesTests
{
    [Fact]
    public void NullValuesOfText_Object_IsDbNull() =>
        KnownNullValues.NullValuesOfText("object").ShouldBe(NullValues.DbNull);

    [Fact]
    public void NullValuesOfText_Vector_IsSqlNull() =>
        KnownNullValues
            .NullValuesOfText("global::Microsoft.Data.SqlTypes.SqlVector<float>")
            .ShouldBe(NullValues.SqlNull);

    [Theory]
    [InlineData("string")]
    [InlineData("global::System.Data.SqlTypes.SqlBytes")]
    public void NullValuesOfText_OtherText_IsNone(string text) =>
        KnownNullValues.NullValuesOfText(text).ShouldBe(NullValues.None);
}
