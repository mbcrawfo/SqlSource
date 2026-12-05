using System;
using System.Linq;
using Shouldly;
using SqlSource.DatabaseTests.TestHarness;
using SqlSource.Repository;
using Xunit;

namespace SqlSource.Tests.TestHarness;

// The reading of a MySQL or MariaDB server's version and the check that a server is the one its image's tag names,
// tested with no server: every refusal of ProblemsOf is a line here, so that the one live test of each engine needs
// only to find none.
public sealed class MySqlFamilyVersionTests
{
    // The version each pin's server reports through VERSION() or its engine's VersionSql, as the findings record them,
    // and the handshake text of MariaDB 10.11, which starts with 5.5.5- before MariaDB 11.0.
    [Theory]
    [InlineData("8.4.13", 8, 4, 13, false)]
    [InlineData("9.7.4", 9, 7, 4, false)]
    [InlineData("9.7.4.1", 9, 7, 4, false)]
    [InlineData("10.11.20-MariaDB-ubu2204", 10, 11, 20, true)]
    [InlineData("11.4.14-MariaDB-ubu2404", 11, 4, 14, true)]
    [InlineData("11.8.10-MariaDB-ubu2404", 11, 8, 10, true)]
    [InlineData("12.3.4-MariaDB-ubu2404", 12, 3, 4, true)]
    [InlineData("5.5.5-10.11.20-MariaDB-ubu2204", 10, 11, 20, true)]
    public void Parse_ServerText_IsItsVersion(string text, int major, int minor, int patch, bool isMariaDb) =>
        MySqlFamilyVersion.Parse(text).ShouldBe(new MySqlFamilyVersion(major, minor, patch, isMariaDb));

    // The prefix goes only when a digit follows it: a server whose own version is 5.5.5 keeps it.
    [Fact]
    public void Parse_PrefixWithoutADigitAfterIt_IsTheVersionItself() =>
        MySqlFamilyVersion.Parse("5.5.5-log").ShouldBe(new MySqlFamilyVersion(5, 5, 5, false));

    [Theory]
    [InlineData("beta")]
    [InlineData("9.7")]
    [InlineData("")]
    public void Parse_TextWithNoVersion_Throws(string text) =>
        Should
            .Throw<FormatException>(() => MySqlFamilyVersion.Parse(text))
            .Message.ShouldBe($"The server's version '{text}' does not start with <major>.<minor>.<patch>.");

    [Theory]
    [InlineData("mysql:9.7.4.1", 9, 7, 4)]
    [InlineData("mysql:8.4.13", 8, 4, 13)]
    [InlineData("mariadb:12.3.4", 12, 3, 4)]
    public void OfTag_PinnedImage_IsItsFirstThreeNumbers(string image, int major, int minor, int patch) =>
        MySqlFamilyVersion.OfTag(image).ShouldBe((major, minor, patch));

    [Theory]
    [InlineData("mysql:9.7")]
    [InlineData("mariadb:latest")]
    public void OfTag_TagWithoutThreeNumbers_Throws(string image) =>
        Should.Throw<FormatException>(() => MySqlFamilyVersion.OfTag(image));

    [Theory]
    [InlineData("mysql:9.7.4.1", "9.7.4.1", false)]
    [InlineData("mysql:8.4.13.1", "8.4.13.1", false)]
    [InlineData("mariadb:12.3.4", "12.3.4-MariaDB-ubu2404", true)]
    [InlineData("mariadb:10.11.20", "10.11.20-MariaDB-ubu2204", true)]
    public void ProblemsOf_PinnedImageAndItsServer_IsEmpty(string image, string text, bool servesMariaDb) =>
        MySqlFamilyVersion
            .ProblemsOf(EngineOf(servesMariaDb), image, text, TagOf(servesMariaDb), servesMariaDb)
            .ShouldBeEmpty();

    [Theory]
    [InlineData("mysql:9.7", false)]
    [InlineData("mariadb:12.3.4.1", true)]
    public void ProblemsOf_TagOfAnotherForm_SaysSo(string image, bool servesMariaDb) =>
        MySqlFamilyVersion
            .ProblemsOf(EngineOf(servesMariaDb), image, "9.7.4", TagOf(servesMariaDb), servesMariaDb)
            .ShouldContain($"The tag of '{image}' is not of the form {TagOf(servesMariaDb)}.");

    [Fact]
    public void ProblemsOf_ImageTheRegistryLacks_SaysSo() =>
        MySqlFamilyVersion
            .ProblemsOf(EngineImage.MySql, "mysql:9.7.5", "9.7.5", MySqlFamilyVersion.MySqlTag, false)
            .ShouldBe(["The registry names no MySQL image 'mysql:9.7.5'."]);

    [Fact]
    public void ProblemsOf_ServerTextNotTheRegistrys_SaysSo() =>
        MySqlFamilyVersion
            .ProblemsOf(
                EngineImage.MariaDb,
                "mariadb:12.3.4",
                "12.3.4-MariaDB-ubu2204",
                MySqlFamilyVersion.MariaDbTag,
                true
            )
            .ShouldBe([
                "The server of 'mariadb:12.3.4' reports '12.3.4-MariaDB-ubu2204', and the registry records "
                    + "'12.3.4-MariaDB-ubu2404'.",
            ]);

    // A server of another major, minor or patch than its tag: the registry's version differs too, so both lines are
    // given.
    [Theory]
    [InlineData("8.7.4")]
    [InlineData("9.6.4")]
    [InlineData("9.7.5")]
    public void ProblemsOf_ServerOfAnotherVersionThanTheTag_SaysSo(string text) =>
        MySqlFamilyVersion
            .ProblemsOf(EngineImage.MySql, "mysql:9.7.4.1", text, MySqlFamilyVersion.MySqlTag, false)
            .ShouldBe([
                $"The server of 'mysql:9.7.4.1' reports '{text}', and the registry records '9.7.4.1'.",
                $"The server of 'mysql:9.7.4.1' is {text}, and its tag names 9.7.4.",
            ]);

    // A MySQL server of the tag's patch and another hotfix, or whose text leaves the hotfix out, as VERSION() does: the
    // registry's version, which names the hotfix, is what tells them apart.
    [Theory]
    [InlineData("9.7.4.2")]
    [InlineData("9.7.4")]
    public void ProblemsOf_MySqlServerOfAnotherHotfix_SaysSo(string text) =>
        MySqlFamilyVersion
            .ProblemsOf(EngineImage.MySql, "mysql:9.7.4.1", text, MySqlFamilyVersion.MySqlTag, false)
            .ShouldBe([$"The server of 'mysql:9.7.4.1' reports '{text}', and the registry records '9.7.4.1'."]);

    [Fact]
    public void ProblemsOf_ServerTextWithNoVersion_SaysSoAndDoesNotThrow() =>
        MySqlFamilyVersion
            .ProblemsOf(EngineImage.MySql, "mysql:9.7.4.1", "beta", MySqlFamilyVersion.MySqlTag, false)
            .ShouldContain("The server's version 'beta' does not start with <major>.<minor>.<patch>.");

    [Theory]
    [InlineData(
        "mysql:9.7.4.1",
        "9.7.4-MariaDB",
        false,
        "The server of 'mysql:9.7.4.1' is MariaDB, and the image is MySQL's."
    )]
    [InlineData(
        "mariadb:12.3.4",
        "12.3.4",
        true,
        "The server of 'mariadb:12.3.4' is not MariaDB, and the image is MariaDB's."
    )]
    public void ProblemsOf_ServerOfTheOtherEngine_SaysSo(string image, string text, bool servesMariaDb, string line) =>
        MySqlFamilyVersion
            .ProblemsOf(EngineOf(servesMariaDb), image, text, TagOf(servesMariaDb), servesMariaDb)
            .ShouldContain(line);

    // Each family line of the registry: its version is what its tag names, its tag is of its engine's form, and the
    // server is MariaDB exactly when the engine is.
    [Theory]
    [MemberData(nameof(FamilyImages))]
    public void Registry_EachFamilyImage_IsWhatItsTagNames(string engine, string image, string version)
    {
        var servesMariaDb = engine == EngineImage.MariaDb.Engine;
        var parsed = MySqlFamilyVersion.Parse(version);

        (parsed.Major, parsed.Minor, parsed.Patch).ShouldBe(MySqlFamilyVersion.OfTag(image));
        EngineImage.TagOf(image).ShouldMatch(TagOf(servesMariaDb));
        parsed.IsMariaDb.ShouldBe(servesMariaDb);
    }

    // A MySQL line of the registry records the version VersionSql gives, @@version_with_update, which names the hotfix
    // as the tag does, so the registry holds the server to its hotfix.
    [Theory]
    [MemberData(nameof(MySqlImages))]
    public void Registry_EachMySqlImage_RecordsItsTagWhole(string image, string version) =>
        version.ShouldBe(EngineImage.TagOf(image));

    [Theory]
    [InlineData(11, 8, 11, 4, false)]
    [InlineData(11, 4, 11, 4, false)]
    [InlineData(11, 4, 11, 8, true)]
    [InlineData(10, 11, 11, 4, true)]
    [InlineData(12, 3, 11, 8, false)]
    public void IsBelow_ServerAgainstAMajorAndMinor_ComparesTheMinorWithinAMajor(
        int serverMajor,
        int serverMinor,
        int major,
        int minor,
        bool below
    ) => new MySqlFamilyVersion(serverMajor, serverMinor, 0, true).IsBelow(major, minor).ShouldBe(below);

    public static TheoryData<string, string, string> FamilyImages =>
        [
            with(
                PinnedImages
                    .Repository.All.Where(image => image.Engine is "mysql" or "mariadb")
                    .Select(image => (image.Engine, image.Image, image.Version))
            ),
        ];

    public static TheoryData<string, string> MySqlImages =>
        [with(PinnedImages.Repository.Of(EngineImage.MySql.Engine).Select(image => (image.Image, image.Version)))];

    private static EngineImage EngineOf(bool servesMariaDb) => servesMariaDb ? EngineImage.MariaDb : EngineImage.MySql;

    private static string TagOf(bool servesMariaDb) =>
        servesMariaDb ? MySqlFamilyVersion.MariaDbTag : MySqlFamilyVersion.MySqlTag;
}
