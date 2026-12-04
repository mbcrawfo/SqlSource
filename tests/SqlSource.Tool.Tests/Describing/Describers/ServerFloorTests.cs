using System;
using System.Globalization;
using System.Linq;
using Shouldly;
using SqlSource.Tool.Describing.Describers;
using Xunit;

namespace SqlSource.Tool.Tests.Describing.Describers;

// The oldest server a describer supports, compared number by number with the version a server reports.
public sealed class ServerFloorTests
{
    // A floor of a major alone, as PostgreSQL's and SQL Server's are, with the versions of both engines' recorded
    // fixtures; then floors with a minor, as a later engine's may be.  A version that gives no number where the floor
    // has a part is not below it, since the tool cannot tell what it is.
    [Theory]
    [InlineData("14", "13.12", true)]
    [InlineData("14", "14.0", false)]
    [InlineData("14", "devel", false)]
    [InlineData("14", "18.6", false)]
    [InlineData("14", "17.0.5015.4", false)]
    [InlineData("14", "9", true)]
    [InlineData("14", "13beta2", true)]
    [InlineData("14", "99999999999", false)]
    [InlineData("14", "4294967309", false)]
    [InlineData("14", "2147483648", false)]
    [InlineData("8.4", "8.0.36", true)]
    [InlineData("8.4", "8.4.0", false)]
    [InlineData("8.4", "8", false)]
    [InlineData("8.4", "8.", false)]
    [InlineData("8.4", "8-3", false)]
    [InlineData("8.4", "8..3", false)]
    [InlineData("8.4", "9.0", false)]
    [InlineData("8.4", "8.10", false)]
    [InlineData("8.4", "8.3.99", true)]
    [InlineData("10.11", "10.6.18-MariaDB", true)]
    [InlineData("10.11", "11.4.2", false)]
    [InlineData("10.11", "10.11.20-MariaDB-ubu2204", false)]
    public void Excludes_Version_ComparesNumberByNumber(string floor, string version, bool expected) =>
        Of(floor).Excludes(version).ShouldBe(expected);

    [Theory]
    [InlineData("14")]
    [InlineData("8.4")]
    [InlineData("10.11")]
    public void ToString_Floor_IsItsPartsJoinedByDots(string floor) => Of(floor).ToString().ShouldBe(floor);

    [Fact]
    public void Constructor_NoPart_Throws() =>
        Should.Throw<ArgumentException>(() => new ServerFloor()).ParamName.ShouldBe("parts");

    [Fact]
    public void Constructor_NegativePart_Throws() =>
        Should.Throw<ArgumentOutOfRangeException>(() => new ServerFloor(8, -1)).ParamName.ShouldBe("parts");

    // The floor keeps its own parts: an array changed after it is given changes nothing.
    [Fact]
    public void Constructor_ArrayChangedAfterwards_KeepsTheFloor()
    {
        int[] parts = [8, 4];
        var floor = new ServerFloor(parts);

        parts[1] = 0;

        floor.ToString().ShouldBe("8.4");
        floor.Excludes("8.0").ShouldBeTrue();
    }

    private static ServerFloor Of(string floor) =>
        new([.. floor.Split('.').Select(static part => int.Parse(part, CultureInfo.InvariantCulture))]);
}
