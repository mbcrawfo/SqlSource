using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace SqlSource.Repository.Tests.Validation;

// tests/DatabaseTests/TestHarness/pinned-images.txt, the one registry of the images the tests run: its reader, on
// made-up text, and the places that write a tag of their own, each of which must hold the registry's.  The facts over
// the scopes and the workflows walk the engines tools/test-scopes.txt declares, not the registry's, so an engine whose
// lines come before its projects is passed over until it is declared.
public sealed partial class PinnedImagesTests
{
    private const string BuildFile = ".github/workflows/build.yml";
    private const string NightlyFile = ".github/workflows/nightly.yml";

    private const string TwoEngines = """
        # A comment, and a blank line after it.

        image alpha default alpha:2.1 2.1
        image alpha floor alpha:1.4 1.4
        image alpha between alpha:1.9 1.9.3-a
        image beta default beta:7 7.0.1
        image beta floor beta:5 5.0.0
        postgis 1.2.3+x
        """;

    [Fact]
    public void Parse_TwoEngines_ReadsEachLine()
    {
        var registry = PinnedImages.Parse(TwoEngines);

        registry.Engines.ShouldBe(["alpha", "beta"]);
        registry
            .Of("alpha")
            .ShouldBe([
                new("alpha", PinnedImageRole.Default, "alpha:2.1", "2.1"),
                new("alpha", PinnedImageRole.Floor, "alpha:1.4", "1.4"),
                new("alpha", PinnedImageRole.Between, "alpha:1.9", "1.9.3-a"),
            ]);
        registry.All.Count.ShouldBe(5);
        registry.PostgisPackage.ShouldBe("1.2.3+x");
    }

    [Fact]
    public void Parse_EngineItLacks_HasNoImages() => PinnedImages.Parse(TwoEngines).Of("gamma").ShouldBeEmpty();

    [Fact]
    public void Parse_CrlfLines_ReadAsLf() =>
        PinnedImages
            .Parse(TwoEngines.Replace("\n", "\r\n", StringComparison.Ordinal))
            .Of("beta")
            .Select(image => image.Version)
            .ShouldBe(["7.0.1", "5.0.0"]);

    // MariaDB's VERSION() is one word with dashes, and is kept whole.
    [Fact]
    public void Parse_VersionWithDashes_IsReadWhole() =>
        PinnedImages
            .Parse(
                "image mariadb default mariadb:12.3.4 12.3.4-MariaDB-ubu2404\n"
                    + "image mariadb floor mariadb:10.11.20 10.11.20-MariaDB-ubu2204\npostgis p\n"
            )
            .Of("mariadb")[0]
            .Version.ShouldBe("12.3.4-MariaDB-ubu2404");

    [Theory]
    [InlineData("pinned alpha default alpha:3 3", "line 9: 'pinned' begins no line")]
    [InlineData("image alpha between alpha:3", "line 9: expected 'image <engine> <role> <image> <version>'")]
    [InlineData("image alpha between alpha:3 3 4", "line 9: expected 'image <engine> <role> <image> <version>'")]
    [InlineData("image alpha newest alpha:3 3", "line 9: 'newest' is no role")]
    [InlineData("image beta between alpha:1.9 1.9", "line 9: the image 'alpha:1.9' is already named")]
    [InlineData("image alpha default alpha:3 3", "the engine 'alpha' has 2 default images")]
    [InlineData("postgis 4.5.6", "2 postgis lines")]
    [InlineData("postgis", "line 9: expected 'postgis <package>'")]
    public void Parse_RefusedLine_ThrowsNamingIt(string line, string reason) =>
        Should.Throw<FormatException>(() => PinnedImages.Parse(TwoEngines + "\n" + line)).Message.ShouldContain(reason);

    [Fact]
    public void Parse_EngineWithoutAFloor_Throws() =>
        Should
            .Throw<FormatException>(() => PinnedImages.Parse("image alpha default alpha:2 2\npostgis p\n"))
            .Message.ShouldContain("the engine 'alpha' has 0 floor images");

    [Fact]
    public void Parse_NoPostgisLine_Throws() =>
        Should
            .Throw<FormatException>(() =>
                PinnedImages.Parse("image alpha default alpha:2 2\nimage alpha floor alpha:1 1\n")
            )
            .Message.ShouldContain("0 postgis lines");

    // The one fact that walks the registry's engines: each, declared or not yet, has a form of its tags.
    [Fact]
    public void Repository_EveryEngine_HasAForm() =>
        PinnedImages.Repository.Engines.ShouldAllBe(engine => PinnedForms.ByEngine.ContainsKey(engine));

    [Theory]
    [InlineData("postgres", "postgres:18.6", true)]
    [InlineData("postgres", "postgres:18", false)]
    [InlineData("postgres", "postgres:18.6.1", false)]
    [InlineData("sqlserver", "mcr.microsoft.com/mssql/server:2017-CU31-GDR19-ubuntu-18.04", true)]
    [InlineData("sqlserver", "mcr.microsoft.com/mssql/server:2022-CU27-ubuntu-22.04", true)]
    [InlineData("sqlserver", "mcr.microsoft.com/mssql/server:2022-latest", false)]
    [InlineData("sqlserver", "postgres:18.6", false)]
    [InlineData("mysql", "mysql:9.7.4.1", true)]
    [InlineData("mysql", "mysql:8.4.13", true)]
    [InlineData("mysql", "mysql:9.7", false)]
    [InlineData("mysql", "mysql:9.7.4.1.2", false)]
    [InlineData("mysql", "mysql:9.7.4-oracle", false)]
    [InlineData("mariadb", "mariadb:12.3.4", true)]
    [InlineData("mariadb", "mariadb:12.3.4.1", false)]
    [InlineData("mariadb", "mariadb:12.3", false)]
    [InlineData("mariadb", "mariadb:10.11.20-noble", false)]
    public void IsPinned_MadeUpImage_IsTheWholeForm(string engine, string image, bool pinned) =>
        PinnedForms.IsPinned(engine, image).ShouldBe(pinned);

    [Fact]
    public void Find_MadeUpText_FindsEachTagAndNoOther() =>
        PinnedForms
            .Find(
                "Run `postgres:14.24`, then postgres:18.6.  Not postgres:18, not sqlsource-postgis:18.6-3.6.4-abc, "
                    + "but mcr.microsoft.com/mssql/server:2019-CU32-GDR12-ubuntu-20.04, mysql:9.7.4.1 and "
                    + "mariadb:10.11.20.  Not mysql:9.7 nor mariadb:11.4-noble, not mysql:9.7.4-oracle, "
                    + "mysql:9.7.4.1.2 or sqlsource-mysql:9.7.4.1, and not mariadb:12.3.4.1, mariadb:10.11.20-noble "
                    + "or sqlsource-mariadb:12.3.4."
            )
            .ShouldBe([
                "postgres:14.24",
                "postgres:18.6",
                "mcr.microsoft.com/mssql/server:2019-CU32-GDR12-ubuntu-20.04",
                "mysql:9.7.4.1",
                "mariadb:10.11.20",
            ]);

    [Fact]
    public void DeclaredEngine_OfTheScopes_HasItsImages() =>
        TestScopes.Repository.Engines.ShouldAllBe(
            engine => PinnedImages.Repository.Of(engine).Count > 0,
            "each engine tools/test-scopes.txt declares should have its lines in the registry"
        );

    // A workflow names an image as `<key>: <tag>`, where the key ends in `image`, in any case, and the tag is literal,
    // as the rows of test-database in build.yml and the env of nightly.yml's engine jobs do.
    [Theory]
    [InlineData("          floor-image: postgres:14.24", "postgres:14.24")]
    [InlineData("  POSTGRES_15_IMAGE: postgres:15.19", "postgres:15.19")]
    [InlineData(
        "  SQLSERVER_2019_IMAGE: mcr.microsoft.com/mssql/server:2019-CU32-GDR12-ubuntu-20.04",
        "mcr.microsoft.com/mssql/server:2019-CU32-GDR12-ubuntu-20.04"
    )]
    [InlineData("    image: postgres:16.15", "postgres:16.15")]
    [InlineData("          postgres-image: ${{ env.POSTGRES_15_IMAGE }}", null)]
    [InlineData("  # floor-image: postgres:14.24", null)]
    [InlineData("  POSTGRES_IMAGE_ID: postgres:14.24", null)]
    [InlineData("          floor-variable: SQLSOURCE_TESTS_POSTGRES_IMAGE", null)]
    public void WorkflowImage_OfMadeUpLines_IsALiteralTagOfAnImageKey(string line, string? image) =>
        WorkflowImages([line]).SingleOrDefault().ShouldBe(image);

    [Fact]
    public void BuildWorkflow_OfEachDeclaredEngine_NamesExactlyItsFloor()
    {
        var images = WorkflowImagesOf(BuildFile);
        foreach (var engine in TestScopes.Repository.Engines)
        {
            OfForm(images, engine)
                .ShouldBe(
                    RegistryImages(engine, PinnedImageRole.Floor),
                    ignoreOrder: true,
                    $"{BuildFile} should name the floor of {engine} once, and no other image of it"
                );
        }
    }

    [Fact]
    public void NightlyWorkflow_OfEachDeclaredEngine_NamesExactlyItsInBetweenImages()
    {
        var images = WorkflowImagesOf(NightlyFile);
        foreach (var engine in TestScopes.Repository.Engines)
        {
            OfForm(images, engine)
                .ShouldBe(
                    RegistryImages(engine, PinnedImageRole.Between),
                    ignoreOrder: true,
                    $"{NightlyFile} should name each in-between image of {engine} once, and no other image of it"
                );
        }
    }

    // An image a workflow names that is of no engine's form, or not the registry's image of the workflow's role, is a
    // tag the registry does not hold.
    [Theory]
    [InlineData(BuildFile, PinnedImageRole.Floor)]
    [InlineData(NightlyFile, PinnedImageRole.Between)]
    public void WorkflowImage_EachOne_IsTheRegistrysOfTheWorkflowsRole(string file, PinnedImageRole role)
    {
        var pinned = PinnedImages.Repository.All.Where(image => image.Role == role).Select(image => image.Image);

        WorkflowImagesOf(file)
            .Where(image => !pinned.Contains(image, StringComparer.Ordinal))
            .ShouldBeEmpty($"{file} names images that are not {role} images of the registry");
    }

    // A fixed list, not a search: the tests and the designs hold made-up and past tags.
    [Theory]
    [InlineData("CONTRIBUTING.md")]
    [InlineData("tests/DatabaseTests/README.md")]
    [InlineData("tests/DatabaseTests/Postgres/README.md")]
    [InlineData("tests/DatabaseTests/SqlServer/README.md")]
    [InlineData("tests/DatabaseTests/MySql/README.md")]
    [InlineData("tests/DatabaseTests/MariaDb/README.md")]
    [InlineData("docs/architecture/bundles.md")]
    [InlineData("examples/SqlServerExamples/docker-compose.yml")]
    [InlineData("examples/PostgresExamples/Postgis/Dockerfile")]
    public void Document_EveryPinnedTag_IsAnImageOfTheRegistry(string document)
    {
        var tags = PinnedForms.Find(File.ReadAllText(RepositoryRoot.Path(document))).ToList();

        tags.ShouldNotBeEmpty($"{document} should name an image of the registry");
        tags.Where(tag => !PinnedImages.Repository.All.Any(image => image.Image == tag))
            .ShouldBeEmpty($"{document} names tags the registry does not hold");
    }

    [Fact]
    public void ExampleCompose_EachImage_IsSqlServersDefault()
    {
        var images = File.ReadAllLines(RepositoryRoot.Path("examples", "SqlServerExamples", "docker-compose.yml"))
            .Select(line => ComposeImagePattern().Match(line))
            .Where(match => match.Success)
            .Select(match => match.Groups[1].Value)
            .ToList();

        images.Count.ShouldBe(2, "examples/SqlServerExamples/docker-compose.yml should have two image lines");
        images.ShouldAllBe(image => image == RegistryImages("sqlserver", PinnedImageRole.Default).Single());
    }

    [Fact]
    public void HarnessDockerfile_ArgPg_IsTheDefaultsTag()
    {
        var postgres = RegistryImages("postgres", PinnedImageRole.Default).Single();

        File.ReadAllLines(RepositoryRoot.Path("tests", "DatabaseTests", "TestHarness", "Postgis", "Dockerfile"))
            .Where(line => line.StartsWith("ARG PG=", StringComparison.Ordinal))
            .ShouldBe([$"ARG PG={postgres[(postgres.LastIndexOf(':') + 1)..]}"]);
    }

    private static List<string> RegistryImages(string engine, PinnedImageRole role) =>
        [.. PinnedImages.Repository.Of(engine).Where(image => image.Role == role).Select(image => image.Image)];

    private static List<string> OfForm(IEnumerable<string> images, string engine) =>
        [.. images.Where(image => PinnedForms.IsPinned(engine, image))];

    private static List<string> WorkflowImagesOf(string file) =>
        WorkflowImages(File.ReadAllLines(RepositoryRoot.Path(file)));

    private static List<string> WorkflowImages(IEnumerable<string> lines) =>
        [
            .. lines
                .Select(line => WorkflowImagePattern().Match(line))
                .Where(match => match.Success)
                .Select(match => match.Groups[1].Value),
        ];

    // `floor-image: postgres:14.24` and `POSTGRES_15_IMAGE: postgres:15.19`, and not
    // `postgres-image: ${{ env.POSTGRES_15_IMAGE }}`: the group is the literal tag.
    [GeneratedRegex(@"^\s*(?i:[\w-]*image):\s*([^\s$#][^\s#]*)\s*$")]
    private static partial Regex WorkflowImagePattern();

    // `    image: mcr.microsoft.com/mssql/server:...` of a service.
    [GeneratedRegex(@"^\s*image:\s*(\S+)\s*$")]
    private static partial Regex ComposeImagePattern();
}
