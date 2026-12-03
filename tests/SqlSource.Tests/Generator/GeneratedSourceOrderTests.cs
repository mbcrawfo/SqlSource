// Shared: tests/SqlSource.Tests.RoslynFloor compiles this file again, on Roslyn 4.14.0.  See AGENTS.md beside it.

using System;
using System.Linq;
using Shouldly;
using SqlSource.Settings;
using SqlSource.Testing;
using SqlSource.Testing.Generator;
using Xunit;

namespace SqlSource.Tests.Generator;

// The files a type's path selects, and the order their queries take in the type's file.
public sealed class GeneratedSourceOrderTests
{
    [Fact]
    public void Run_SeveralFiles_OrdersMembersByFilePathIgnoringCaseThenByPositionInTheFile()
    {
        var run = GeneratorHarness.Run(
            OutputKind.Sql,
            GeneratorHarness.SampleSource(null),
            new SqlFile(GeneratorHarness.PathOf("c.sql"), "-- name: Fifth\nSELECT 5;\n"),
            new SqlFile(GeneratorHarness.PathOf("B.sql"), "-- name: Third\nSELECT 3;\n-- name: Fourth\nSELECT 4;\n"),
            new SqlFile(GeneratorHarness.PathOf("a.sql"), "-- name: Second\nSELECT 2;\n"),
            new SqlFile(GeneratorHarness.PathOf("A_First.SQL"), "SELECT 1;\n"),
            new SqlFile(GeneratorHarness.PathOf("Sub/Nested.sql"), "SELECT 0;\n"),
            new SqlFile("/app/Other/Elsewhere.sql", "SELECT 0;\n")
        );

        run.ShouldBeClean();
        run.Sources[GeneratorHarness.SampleFile]
            .Split('\n')
            .Where(line => line.Contains("public const string", StringComparison.Ordinal))
            .Select(line => line.Trim())
            .ShouldBe([
                "public const string Second = \"SELECT 2;\";",
                "public const string A_First = \"SELECT 1;\";",
                "public const string Third = \"SELECT 3;\";",
                "public const string Fourth = \"SELECT 4;\";",
                "public const string Fifth = \"SELECT 5;\";",
            ]);
    }

    [Theory]
    [InlineData("../Queries/Users.sql", "FromQueriesUsers")]
    [InlineData("..\\Queries\\USERS.SQL", "FromQueriesUsers")]
    [InlineData("../Queries", "FromQueriesOrders", "FromQueriesUsers")]
    [InlineData("Sub", "FromSub")]
    [InlineData("./Sub/", "FromSub")]
    [InlineData(".", "FromSample", "FromRepo")]
    [InlineData("", "FromSample")]
    public void Run_Source_SelectsAFileOrTheFilesOfAFolder(string path, params string[] expectedMembers)
    {
        var run = GeneratorHarness.Run(
            OutputKind.Sql,
            $$"""
            using SqlSource;

            namespace App;

            [SqlSourceGenerate(Source = @"{{path}}")]
            public partial class Sample;
            """,
            new SqlFile(GeneratorHarness.UsersPath, "-- name: FromRepo\nSELECT 1;\n"),
            new SqlFile(GeneratorHarness.PathOf("Sample.sql"), "-- name: FromSample\nSELECT 5;\n"),
            new SqlFile(GeneratorHarness.PathOf("Sub/Users.sql"), "-- name: FromSub\nSELECT 2;\n"),
            new SqlFile("/app/Queries/Users.sql", "-- name: FromQueriesUsers\nSELECT 3;\n"),
            new SqlFile("/app/Queries/Orders.sql", "-- name: FromQueriesOrders\nSELECT 4;\n")
        );

        run.ShouldBeClean();
        run.Sources[GeneratorHarness.SampleFile]
            .Split('\n')
            .Where(line => line.Contains("public const string", StringComparison.Ordinal))
            .Select(line => line.Trim().Split(' ')[3])
            .ShouldBe(expectedMembers);
    }

    [Fact]
    public void Run_WindowsPaths_ResolveTheSameWay()
    {
        var run = GeneratorHarness.Run(
            OutputKind.Sql,
            [
                new SourceFile(
                    @"C:\app\Repo\Sample.cs",
                    "[SqlSource.SqlSourceGenerate(Source = \".\")]\n"
                        + "public partial class Sample { public string Value => Sql.GetUser; }\n"
                ),
            ],
            [new SqlFile(@"c:\App\repo\Users.sql", SqlTexts.GetUser)],
            settings: GeneratorHarness.InNestedClass
        );

        run.ShouldBeClean();
        run.Sources["Sample.g.cs"].ShouldContain("/// The <c>GetUser</c> query from <c>Users.sql</c>.\n");
    }

    [Fact]
    public void Run_FileSharedByTwoTypes_GivesBothItsConstants()
    {
        var run = GeneratorHarness.Run(
            OutputKind.Sql,
            """
            using SqlSource;

            namespace App;

            [SqlSourceGenerate(Source = ".")]
            public partial class First
            {
                public static string Value => GetUser;
            }

            [SqlSourceGenerate(Source = "Users.sql")]
            public partial class Second
            {
                public static string Value => GetUser;
            }
            """,
            GeneratorHarness.UsersFile
        );

        run.ShouldBeClean();
        run.Sources["App.First.g.cs"].ShouldContain("public const string GetUser = \"SELECT 1;\";");
        run.Sources["App.Second.g.cs"].ShouldContain("public const string GetUser = \"SELECT 1;\";");
    }
}
