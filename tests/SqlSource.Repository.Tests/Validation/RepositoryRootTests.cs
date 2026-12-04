using System;
using System.IO;
using Shouldly;
using Xunit;

namespace SqlSource.Repository.Tests.Validation;

// The run-time check of RepositoryRoot, on small scopes texts and projects of its own, so that no test here depends
// on the real table.  The tests of PathFor read real folders of the repository.
public sealed class RepositoryRootTests
{
    private const string Pg = TestScopes.AssemblyPrefix + "PgTests";
    private const string Ms = TestScopes.AssemblyPrefix + "MsTests";

    // A broad line under the engines' lines, as the real table has, so that a folder decided by its own path and not
    // by the files it holds would fall in it.
    private static readonly TestScopes Scopes = TestScopes.Parse(
        """
        engine postgres
        engine sqlserver
        project postgres tests/PgTests/PgTests.csproj
        project sqlserver tests/MsTests/MsTests.csproj
        sqlserver tests/PgTests/Shared/*
        postgres tests/PgTests/*
        sqlserver tests/MsTests/*
        none docs/*
        none tests/*
        """
    );

    private static readonly string[] Describers = ["tests", "SqlSource.Tool.Tests", "Fixtures", "Describers"];

    private static readonly TestScopes DescriberScopes = TestScopes.Parse(
        """
        engine postgres
        project postgres tests/PgTests/PgTests.csproj
        postgres tests/SqlSource.Tool.Tests/Fixtures/Describers/postgres/*
        none tests/*
        """
    );

    [Fact]
    public void Check_PathOfTheOtherEngine_ThrowsNamingTheScopesFile()
    {
        var thrown = Should.Throw<InvalidOperationException>(() =>
            RepositoryRoot.Check(Pg, "tests/MsTests/schema.sql", Scopes)
        );

        thrown.Message.ShouldContain(Pg);
        thrown.Message.ShouldContain("tests/MsTests/schema.sql");
        thrown.Message.ShouldContain("is sqlserver", Case.Sensitive);
        thrown.Message.ShouldContain("tools/test-scopes.txt");
    }

    // A scope of two of three engines runs a project of either, and refuses the third's, naming the list as the file
    // writes it.
    [Fact]
    public void Check_PathOfTwoOfThreeEngines_ThrowsOnlyForTheThird()
    {
        var scopes = TestScopes.Parse(
            """
            engine alpha
            engine beta
            engine gamma
            project alpha tests/A/A.csproj
            project beta tests/B/B.csproj
            project gamma tests/C/C.csproj
            alpha,beta shared/ab/*
            """
        );

        Should.NotThrow(() => RepositoryRoot.Check(TestScopes.AssemblyPrefix + "A", "shared/ab/x.cs", scopes));
        Should.NotThrow(() => RepositoryRoot.Check(TestScopes.AssemblyPrefix + "B", "shared/ab/x.cs", scopes));
        var thrown = Should.Throw<InvalidOperationException>(() =>
            RepositoryRoot.Check(TestScopes.AssemblyPrefix + "C", "shared/ab/x.cs", scopes)
        );

        thrown.Message.ShouldContain("is alpha,beta", Case.Sensitive);
    }

    [Fact]
    public void Check_PathOfNone_ThrowsForAContainerProject() =>
        Should.Throw<InvalidOperationException>(() => RepositoryRoot.Check(Ms, "docs/guide/README.md", Scopes));

    [Fact]
    public void Check_FolderWithAFileOfTheOtherEngine_Throws()
    {
        var thrown = Should.Throw<InvalidOperationException>(() =>
            RepositoryRoot.Check(Pg, "tests/PgTests/", Scopes, ["tests/PgTests/a.sql", "tests/PgTests/Shared/b.sql"])
        );

        thrown.Message.ShouldContain("tests/PgTests/Shared/b.sql under tests/PgTests/");
    }

    [Fact]
    public void Check_FolderOfTheProjectsOwnScope_Passes() =>
        Should.NotThrow(() =>
            RepositoryRoot.Check(Pg, "tests/PgTests/", Scopes, ["tests/PgTests/a.sql", "tests/PgTests/Cases/b.json"])
        );

    [Fact]
    public void Check_UnlistedProject_PassesEverything() =>
        Should.NotThrow(() =>
            RepositoryRoot.Check("OtherTests", "docs", Scopes, ["docs/guide/README.md", "tests/MsTests/b.sql"])
        );

    [Fact]
    public void PathFor_FolderOfTheProjectsOwnScope_IsTheFolder() =>
        RepositoryRoot
            .PathFor(Pg, DescriberScopes, [.. Describers, "postgres"])
            .ShouldBe(RepositoryRoot.Path([.. Describers, "postgres"]));

    [Fact]
    public void PathFor_FolderOutsideTheProjectsScope_Throws()
    {
        var thrown = Should.Throw<InvalidOperationException>(() =>
            RepositoryRoot.PathFor(Pg, DescriberScopes, Describers)
        );

        thrown.Message.ShouldContain("tests/SqlSource.Tool.Tests/Fixtures/Describers/");
    }

    [Fact]
    public void PathFor_AboveTheRoot_Throws() =>
        Should.Throw<ArgumentException>(() => RepositoryRoot.PathFor(Pg, DescriberScopes, "..", "elsewhere"));

    [Fact]
    public void PathFor_UnlistedProject_PassesUnchecked() =>
        RepositoryRoot
            .PathFor("OtherTests", Scopes, "docs", "guide", "README.md")
            .ShouldBe(RepositoryRoot.Path("docs", "guide", "README.md"));

    // This project's own bin/ and obj/, which its build makes, are put in the other engine, and one of its sources is
    // too: the check never lists the build output, and still lists every other file of the folder.
    [Fact]
    public void PathFor_FolderWithBinAndObjOfTheOtherEngine_ChecksOnlyItsOtherFiles()
    {
        string[] folder = ["tests", "SqlSource.Repository.Tests"];
        Directory.Exists(RepositoryRoot.Path([.. folder, "bin"])).ShouldBeTrue();
        Directory.Exists(RepositoryRoot.Path([.. folder, "obj"])).ShouldBeTrue();
        const string Engines = "engine postgres\nengine sqlserver\n";
        const string Build = """
            project postgres tests/PgTests/PgTests.csproj
            sqlserver tests/SqlSource.Repository.Tests/bin/*
            sqlserver tests/SqlSource.Repository.Tests/obj/*
            postgres tests/SqlSource.Repository.Tests/*
            """;
        var source = "tests/SqlSource.Repository.Tests/Validation/RepositoryRootTests.cs";

        _ = Should.NotThrow(() => RepositoryRoot.PathFor(Pg, TestScopes.Parse(Engines + Build), folder));
        var thrown = Should.Throw<InvalidOperationException>(() =>
            RepositoryRoot.PathFor(Pg, TestScopes.Parse($"{Engines}sqlserver {source}\n{Build}"), folder)
        );

        thrown.Message.ShouldContain(source);
    }

    [Fact]
    public void RunningProject_InThisProject_IsSqlSourceRepositoryTests() =>
        RepositoryRoot.RunningProject.ShouldBe("SqlSource.Repository.Tests");
}
