using Shouldly;
using SqlSource.Snapshot;
using SqlSource.Tool.Describing.MySql;
using SqlSource.Tool.Describing.MySql.Types;
using Xunit;

namespace SqlSource.Tool.Tests.Describing.MySql;

// The one mapping of a wire definition to a type: each row it accepts as the server's metadata was measured, and each
// wire type it refuses, by the wire type's name.
public sealed class MySqlFamilyTypesTests
{
    private static MySqlFamilyColumnDefinition Define(int type, long length, int characterSet, int flags) =>
        new("app", "t", "t", "c", "c", characterSet, length, type, flags, 0);

    public static TheoryData<int, long, int, int, string, bool, int?> Accepted =>
        new()
        {
            { 3, 11, 63, 0, "int", false, null },
            { 3, 10, 63, 32, "int", true, null },
            { 1, 4, 63, 0, "tinyint", false, null },
            { 1, 3, 63, 32, "tinyint", true, null },
            { 1, 1, 63, 0, "tinyint", false, null },
            { 2, 6, 63, 0, "smallint", false, null },
            { 2, 5, 63, 32, "smallint", true, null },
            { 9, 9, 63, 0, "mediumint", false, null },
            { 9, 8, 63, 32, "mediumint", true, null },
            { 8, 20, 63, 0, "bigint", false, null },
            { 8, 20, 63, 32, "bigint", true, null },
            { 253, 400, 255, 4097, "varchar", false, 100 },
            { 15, 400, 255, 4097, "varchar", false, 100 },
            { 253, 65532, 255, 0, "varchar", false, 16383 },
            { 254, 8, 224, 4097, "char", false, 2 },
            { 252, 262140, 45, 16, "text", false, null },
        };

    // Each accepted row gives the whole record, the one that 1-2's map reads, and its name.
    [Theory]
    [MemberData(nameof(Accepted))]
    public void FromDefinition_AcceptedRow_GivesTheRecord(
        int type,
        long length,
        int characterSet,
        int flags,
        string dataType,
        bool isUnsigned,
        int? characters
    )
    {
        var outcome = MySqlFamilyTypes.FromDefinition(Define(type, length, characterSet, flags));

        outcome.Succeeded.ShouldBeTrue();
        outcome.Value.ShouldBe(MySqlFamilyTypes.Of(dataType, isUnsigned, characters));
        outcome.Value.Name.ShouldBe(
            dataType + (isUnsigned ? " unsigned" : "") + (dataType is "char" or "varchar" ? $"({characters})" : "")
        );
    }

    public static TheoryData<int, long, int, int, string> Refused =>
        new()
        {
            { 6, 0, 63, 128, "NULL" },
            { 5, 22, 63, 129, "DOUBLE" },
            { 253, 64, 63, 128, "VAR_STRING" },
            { 254, 16, 63, 128, "STRING" },
            { 254, 24, 255, 256, "STRING" },
            { 254, 20, 255, 2048, "STRING" },
            { 252, 65535, 63, 144, "BLOB" },
            { 252, 67108860, 255, 16, "BLOB" },
            { 253, 401, 255, 4097, "VAR_STRING" },
            { 99, 0, 63, 0, "99" },
        };

    // Each wire type the slice does not map is refused, and the refusal is the wire type's name.
    [Theory]
    [MemberData(nameof(Refused))]
    public void FromDefinition_RefusedRow_GivesTheWireName(
        int type,
        long length,
        int characterSet,
        int flags,
        string expected
    )
    {
        var outcome = MySqlFamilyTypes.FromDefinition(Define(type, length, characterSet, flags));

        outcome.Succeeded.ShouldBeFalse();
        outcome.Failure.ShouldBe(expected);
    }

    // The names of the protocol, and the digits of a number it has no name for.
    [Theory]
    [InlineData(0, "DECIMAL")]
    [InlineData(12, "DATETIME")]
    [InlineData(246, "NEWDECIMAL")]
    [InlineData(255, "GEOMETRY")]
    [InlineData(14, "14")]
    public void WireName_Type_IsTheProtocolsName(int type, string expected) =>
        MySqlFamilyTypes.WireName(type).ShouldBe(expected);

    // The record has no precision, scale, fractional seconds or labels.
    [Fact]
    public void Of_Char_HasOnlyItsLength()
    {
        var type = MySqlFamilyTypes.Of("char", false, 2);

        type.ShouldBe(new MySqlType("char(2)", "char", false, 2, null, null, null, null));
    }
}
