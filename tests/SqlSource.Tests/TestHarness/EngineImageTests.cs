using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using SqlSource.DatabaseTests.TestHarness;
using SqlSource.Repository;
using Xunit;
using Xunit.Sdk;

namespace SqlSource.Tests.TestHarness;

// What the containers of every engine share, tested here with no server: the gates on a server's version, each of
// which takes the version it is asked about so that a test names it; the tag of an image; each engine's images, which
// are the registry's, its start policy and its recorded majors; the reading of a version; and the start that disposes
// a container whose start threw.
public sealed class EngineImageTests
{
    [Theory]
    [InlineData(18, 18)]
    [InlineData(17, 17)]
    public void SkipBelow_ServerOfThatMajor_DoesNotSkip(int server, int major) =>
        Should.NotThrow(() => EngineImage.SkipBelow(server, major, "a reason"));

    [Theory]
    [InlineData(17, 18)]
    [InlineData(14, 17)]
    public void SkipBelow_ServerBeforeThatMajor_SkipsWithTheReason(int server, int major) =>
        Should
            .Throw<SkipException>(() => EngineImage.SkipBelow(server, major, "a reason"))
            .Message.ShouldEndWith("a reason");

    [Theory]
    [InlineData("postgres", 14)]
    [InlineData("postgres", 18)]
    [InlineData("sqlserver", 14)]
    [InlineData("sqlserver", 17)]
    [InlineData("mysql", 8)]
    [InlineData("mysql", 9)]
    [InlineData("mariadb", 10)]
    [InlineData("mariadb", 12)]
    public void SkipUnlessRecordedMajor_RecordedMajor_DoesNotSkip(string engine, int server) =>
        Should.NotThrow(() => EngineImageNamed(engine).SkipUnlessRecordedMajor(server, "The things"));

    [Theory]
    [InlineData("postgres", "The things are pinned for PostgreSQL 14 and 18 alone.")]
    [InlineData("sqlserver", "The things are pinned for SQL Server 14 and 17 alone.")]
    [InlineData("mysql", "The things are pinned for MySQL 8 and 9 alone.")]
    [InlineData("mariadb", "The things are pinned for MariaDB 10 and 12 alone.")]
    public void SkipUnlessRecordedMajor_OtherMajor_SkipsNamingTheRecordedOnes(string engine, string message) =>
        Should
            .Throw<SkipException>(() => EngineImageNamed(engine).SkipUnlessRecordedMajor(16, "The things"))
            .Message.ShouldEndWith(message);

    [Theory]
    [InlineData("postgres:99.99", "99.99")]
    [InlineData("mcr.microsoft.com/mssql/server:2099-CU99-GDR99-ubuntu-99.04", "2099-CU99-GDR99-ubuntu-99.04")]
    [InlineData("mysql:99.9.9.1", "99.9.9.1")]
    public void TagOf_PinnedImage_IsWhatFollowsTheLastColon(string image, string tag) =>
        EngineImage.TagOf(image).ShouldBe(tag);

    [Theory]
    [MemberData(nameof(Engines))]
    public void Default_OfEachEngine_IsItsDefaultImage(string engine) =>
        EngineImageNamed(engine).Default.ShouldBe(ImagesOf(engine, PinnedImageRole.Default).ShouldHaveSingleItem());

    [Theory]
    [MemberData(nameof(Engines))]
    public void Floor_OfEachEngine_IsItsFloorImage(string engine) =>
        EngineImageNamed(engine).Floor.ShouldBe(ImagesOf(engine, PinnedImageRole.Floor).ShouldHaveSingleItem());

    [Theory]
    [MemberData(nameof(Engines))]
    public void Between_OfEachEngine_IsItsInBetweenImages(string engine) =>
        EngineImageNamed(engine).Between.ShouldBe(ImagesOf(engine, PinnedImageRole.Between));

    // SQL Server's containers start again after sqlservr's crash (TD-0072); the others' start once.
    [Theory]
    [InlineData("postgres", nameof(ContainerStartPolicy.Once))]
    [InlineData("sqlserver", nameof(ContainerStartPolicy.AgainAfterSqlServerCrash))]
    [InlineData("mysql", nameof(ContainerStartPolicy.Once))]
    [InlineData("mariadb", nameof(ContainerStartPolicy.Once))]
    public void Start_OfEachEngine_IsItsPolicy(string engine, string start) =>
        EngineImageNamed(engine).Start.ToString().ShouldBe(start);

    [Theory]
    [InlineData("postgres", new[] { 14, 18 })]
    [InlineData("sqlserver", new[] { 14, 17 })]
    [InlineData("mysql", new[] { 8, 9 })]
    [InlineData("mariadb", new[] { 10, 12 })]
    public void RecordedMajors_OfEachEngine_AreItsFloorsAndDefaults(string engine, int[] majors) =>
        EngineImageNamed(engine).RecordedMajors.ShouldBe(majors);

    [Theory]
    [InlineData("18.6", 18)]
    [InlineData("14.0.3560.2", 14)]
    [InlineData("12.3.4-MariaDB-ubu2404", 12)]
    [InlineData("18beta1", 18)]
    [InlineData("19devel", 19)]
    public void MajorOf_Version_IsItsLeadingDigits(string version, int major) =>
        EngineImage.MajorOf(version).ShouldBe(major);

    [Fact]
    public void MajorOf_TextWithNoLeadingDigit_Throws() =>
        Should
            .Throw<FormatException>(() => EngineImage.MajorOf("beta1"))
            .Message.ShouldBe("The version 'beta1' does not start with a digit.");

    [Fact]
    public void VersionOf_PinnedImage_IsTheRegistrysVersion()
    {
        EngineImage.Postgres.VersionOf("postgres:14.24").ShouldBe("14.24");
        EngineImage
            .SqlServer.VersionOf("mcr.microsoft.com/mssql/server:2017-CU31-GDR19-ubuntu-18.04")
            .ShouldBe("14.0.3560.2");
        EngineImage.MySql.VersionOf("mysql:8.4.13.1").ShouldBe("8.4.13.1");
        EngineImage.MariaDb.VersionOf("mariadb:11.4.14").ShouldBe("11.4.14-MariaDB-ubu2404");
    }

    // An image of another engine, or one the registry does not name, has no version there.
    [Fact]
    public void VersionOf_ImageItDoesNotPin_IsNull()
    {
        EngineImage.Postgres.VersionOf("postgres:99.99").ShouldBeNull();
        EngineImage.SqlServer.VersionOf(EngineImage.Postgres.Default).ShouldBeNull();
        EngineImage.MySql.VersionOf(EngineImage.MariaDb.Default).ShouldBeNull();
    }

    [Fact]
    public async Task StartOnceAsync_StartThatThrows_DisposesTheContainerAndRethrows()
    {
        await using var container = new FakeStartingContainer(new InvalidOperationException("It did not start."));

        var exception = await Should.ThrowAsync<InvalidOperationException>(() =>
            EngineImage.StartOnceAsync(() => container, TestContext.Current.CancellationToken)
        );

        exception.Message.ShouldBe("It did not start.");
        container.Disposals.ShouldBe(1);
    }

    [Fact]
    public async Task StartOnceAsync_StartThatSucceeds_ReturnsTheContainerUndisposed()
    {
        await using var container = new FakeStartingContainer();

        var started = await EngineImage.StartOnceAsync(() => container, TestContext.Current.CancellationToken);

        started.ShouldBeSameAs(container);
        container.Starts.ShouldBe(1);
        container.Disposals.ShouldBe(0);
    }

    public static TheoryData<string> Engines => [with(EngineImage.All.Select(static engine => engine.Engine))];

    private static EngineImage EngineImageNamed(string engine) =>
        EngineImage.All.SingleOrDefault(image => image.Engine == engine)
        ?? throw new ArgumentOutOfRangeException(nameof(engine), engine, "No such engine.");

    private static string[] ImagesOf(string engine, PinnedImageRole role) =>
        [.. PinnedImages.Repository.Of(engine).Where(image => image.Role == role).Select(image => image.Image)];
}
