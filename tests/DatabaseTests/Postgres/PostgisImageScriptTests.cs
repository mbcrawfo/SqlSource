using System;
using System.IO;
using System.Threading.Tasks;
using Shouldly;
using SqlSource.DatabaseTests.TestHarness;
using SqlSource.Repository;
using SqlSource.Testing;
using SqlSource.Tool.Testing;
using Xunit;

namespace SqlSource.DatabaseTests.Postgres;

// tools/build-postgis-image.sh, which CI runs before the tests, builds the image under the name that PostgisContainer
// looks for.  Were the two names to differ, the tests would build the image again themselves, and a failed build would
// show as their errors again, not as the step's.  The script starts no container, so this is in no collection.
public sealed class PostgisImageScriptTests
{
    [Theory]
    [InlineData("postgres:18.6")]
    [InlineData("postgres:14.24")]
    public async Task Name_PostgresImage_IsTheHarnesss(string postgres) =>
        (await NameAsync(postgres)).ShouldBe(PostgisContainer.ImageOf(postgres));

    [Fact]
    public async Task Name_NoImage_IsTheHarnesssOnTheDefaultImage() =>
        (await NameAsync()).ShouldBe(PostgisContainer.ImageOf(EngineImage.Postgres.Default));

    // A checkout with CRLF line endings, which git may give on Windows, names the image that the harness names, whether
    // the Dockerfile or the registry of images has them.  The script takes the repository's root from its own place, so
    // a copy of it runs on copies of the files it reads and of the two scripts it sources.
    [Theory]
    [InlineData("Postgis/Dockerfile")]
    [InlineData("pinned-images.txt")]
    public async Task Name_HarnessFileWithCrlf_IsTheHarnesss(string crlfFile)
    {
        using var copy = new TempFolder();
        string[] files =
        [
            "tools/build-postgis-image.sh",
            "tools/platform.sh",
            "tools/pinned-images.sh",
            "tests/DatabaseTests/TestHarness/pinned-images.txt",
            "tests/DatabaseTests/TestHarness/Postgis/Dockerfile",
        ];
        foreach (var file in files)
        {
            var text = await File.ReadAllTextAsync(
                RepositoryRoot.Path(file.Split('/')),
                TestContext.Current.CancellationToken
            );
            if (file == $"tests/DatabaseTests/TestHarness/{crlfFile}")
            {
                text = text.Replace("\r\n", "\n", StringComparison.Ordinal)
                    .Replace("\n", "\r\n", StringComparison.Ordinal);
                text.ShouldContain("\r\n");
            }

            _ = copy.WriteFile(file, text);
        }

        (await NameAsync(copy.PathOf("tools/build-postgis-image.sh"), copy.Path)).ShouldBe(
            PostgisContainer.ImageOf(EngineImage.Postgres.Default)
        );

        // The name drops what follows the package's first `+`, so it would not show a carriage return kept on the
        // postgis line: the two readers' own output is compared too, whole.
        var reader = copy.WriteFile(
            "tools/read-registry.sh",
            "source tools/pinned-images.sh\npinned_images postgres default\npostgis_package\n"
        );
        var read = await PostgisImageScript.RunCopyAsync(reader, copy.Path);
        read.ExitCode.ShouldBe(0, read.Error);
        read.Output.ShouldBe($"{EngineImage.Postgres.Default}\n{PostgisContainer.Package}\n");
    }

    // The name that the script prints for --name and the arguments given, which builds nothing.
    private static async Task<string> NameAsync(params string[] arguments) =>
        Succeeded(await PostgisImageScript.RunAsync(["--name", .. arguments]));

    private static async Task<string> NameAsync(string script, string folder) =>
        Succeeded(await PostgisImageScript.RunCopyAsync(script, folder, "--name"));

    private static string Succeeded(ProgramResult result)
    {
        result.ExitCode.ShouldBe(0, result.Error);
        return result.Output.Trim();
    }
}
