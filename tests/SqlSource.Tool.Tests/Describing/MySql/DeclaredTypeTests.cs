using Shouldly;
using SqlSource.Tool.Describing.MySql.Statements;
using SqlSource.Tool.Describing.MySql.Types;
using Xunit;

namespace SqlSource.Tool.Tests.Describing.MySql;

// The reader of a declared type, the only check a declaration gets since it is never sent to the server: each text of
// its grammar gives the record the describer reads, and each near miss gives nothing.
public sealed class DeclaredTypeTests
{
    public static TheoryData<string, string, bool, int?> Accepted =>
        new()
        {
            { "int", "int", false, null },
            { "INTEGER", "int", false, null },
            { "Int  Unsigned", "int", true, null },
            { "tinyint", "tinyint", false, null },
            { "TINYINT UNSIGNED", "tinyint", true, null },
            { "smallint", "smallint", false, null },
            { "smallint unsigned", "smallint", true, null },
            { "mediumint", "mediumint", false, null },
            { "mediumint\tunsigned", "mediumint", true, null },
            { "bigint", "bigint", false, null },
            { "bigint\r\n unsigned", "bigint", true, null },
            { "integer unsigned", "int", true, null },
            { " varchar ( 100 ) ", "varchar", false, 100 },
            { "varchar(0100)", "varchar", false, 100 },
            { "CHAR(255)", "char", false, 255 },
            { "char(1)", "char", false, 1 },
            { "varchar(16383)", "varchar", false, 16383 },
            { "TEXT", "text", false, null },
        };

    // Each accepted text gives the record that the wire's reading of the same type gives.
    [Theory]
    [MemberData(nameof(Accepted))]
    public void Read_AcceptedText_GivesTheRecord(string text, string dataType, bool isUnsigned, int? length) =>
        DeclaredType.Read(text).ShouldBe(MySqlFamilyTypes.Of(dataType, isUnsigned, length));

    // The name of a declared type is spelled as the catalog spells it, with no display width.
    [Fact]
    public void Read_UnsignedInteger_IsNamedAsTheCatalogNamesIt() =>
        DeclaredType.Read("Int  Unsigned")!.Name.ShouldBe("int unsigned");

    // A declared type outside the grammar gives nothing.
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("char")]
    [InlineData("char(0)")]
    [InlineData("char(256)")]
    [InlineData("varchar(0)")]
    [InlineData("varchar(16384)")]
    [InlineData("varchar(-1)")]
    [InlineData("varchar(+1)")]
    [InlineData("varchar(1.5)")]
    [InlineData("varchar(100")]
    [InlineData("varchar100)")]
    [InlineData("varchar()")]
    [InlineData("varchar(99999999999999999999)")]
    [InlineData("int(11)")]
    [InlineData("int signed")]
    [InlineData("unsigned")]
    [InlineData("int unsigned unsigned")]
    [InlineData("bigint unsigned zerofill")]
    [InlineData("text unsigned")]
    [InlineData("text(10)")]
    [InlineData("tinytext")]
    [InlineData("decimal(10,2)")]
    [InlineData("varchar(１００)")]
    [InlineData("int; drop table victim")]
    public void Read_NearMiss_GivesNothing(string text) => DeclaredType.Read(text).ShouldBeNull();

    // The message that says why a declaration was not read is a constant of the reader.
    [Fact]
    public void NotRead_IsTheReason() => DeclaredType.NotRead.ShouldBe("it is not a type the describer reads");
}
