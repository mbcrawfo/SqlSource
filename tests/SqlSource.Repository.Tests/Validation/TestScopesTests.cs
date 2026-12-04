using System;
using Shouldly;
using Xunit;

namespace SqlSource.Repository.Tests.Validation;

// The reader of tools/test-scopes.txt, tested on small texts of three invented engines, so that no name is special:
// the grammar, the pattern language, which line wins, and the lines that name a test project.  The file itself is
// checked by TestScopesFileTests.
public sealed class TestScopesTests
{
    private const string Alpha = TestScopes.AssemblyPrefix + "A";
    private const string Beta = TestScopes.AssemblyPrefix + "B";
    private const string Gamma = TestScopes.AssemblyPrefix + "C";

    private const string Engines = "engine alpha\nengine beta\nengine gamma\n";

    private static readonly TestScopes Three = TestScopes.Parse(
        """
        engine alpha
        engine beta
        engine gamma
        project alpha tests/A/A.csproj
        project beta tests/B/B.csproj
        project gamma tests/C/C.csproj
        none shared/docs/*
        alpha,beta shared/ab/*
        gamma shared/c/*
        all shared/*
        """
    );

    [Fact]
    public void Engines_ThreeDeclared_AreInTheOrderOfTheirLines() => Three.Engines.ShouldBe(["alpha", "beta", "gamma"]);

    [Fact]
    public void Of_FirstMatchingLine_Decides()
    {
        Three.Of("shared/docs/x").ShouldBe(TestScope.None);
        Three.Of("shared/c/x").ShouldBe(TestScope.For("gamma"));
        Three.Of("shared/x").ShouldBe(TestScope.All);
    }

    [Fact]
    public void Of_NoMatchingLine_IsAll() => Three.Of("elsewhere/x").ShouldBe(TestScope.All);

    [Fact]
    public void Of_List_IncludesItsEnginesAlone()
    {
        var scope = Three.Of("shared/ab/x");

        scope.Includes("alpha").ShouldBeTrue();
        scope.Includes("beta").ShouldBeTrue();
        scope.Includes("gamma").ShouldBeFalse();
        scope.ToString().ShouldBe("alpha,beta");
    }

    [Fact]
    public void Parse_ListInAnotherOrder_IsTheSameScope() =>
        TestScopes.Parse(Engines + "beta,alpha a/*\n").Of("a/x").ShouldBe(TestScope.For("alpha", "beta"));

    [Fact]
    public void ToString_NoneAndAll_AreTheFilesWords()
    {
        TestScope.None.ToString().ShouldBe("none");
        TestScope.All.ToString().ShouldBe("all");
    }

    [Fact]
    public void Equals_NoneAllAndAList_AreThreeScopes()
    {
        TestScope.All.ShouldNotBe(TestScope.None);
        TestScope.For("alpha").ShouldNotBe(TestScope.All);
        TestScope.For("alpha").ShouldNotBe(TestScope.None);
        TestScope.For("alpha").ShouldNotBe(TestScope.For("alpha", "beta"));
    }

    [Fact]
    public void Includes_All_IsTrueForAnEngineDeclaredNowhere() => TestScope.All.Includes("delta").ShouldBeTrue();

    [Fact]
    public void Of_BackslashSeparators_MatchAsSlashes() =>
        Three.Of(@"shared\ab\x").ShouldBe(TestScope.For("alpha", "beta"));

    [Fact]
    public void Runs_None_RunsNoListedProject()
    {
        Three.Runs(Alpha, TestScope.None).ShouldBeFalse();
        Three.Runs(Beta, TestScope.None).ShouldBeFalse();
        Three.Runs(Gamma, TestScope.None).ShouldBeFalse();
    }

    [Fact]
    public void Runs_OwnEngine_IsTrue() => Three.Runs(Gamma, TestScope.For("gamma")).ShouldBeTrue();

    [Fact]
    public void Runs_ListWithTheEngine_IsTrue()
    {
        Three.Runs(Alpha, TestScope.For("alpha", "beta")).ShouldBeTrue();
        Three.Runs(Beta, TestScope.For("alpha", "beta")).ShouldBeTrue();
    }

    [Fact]
    public void Runs_ListWithoutTheEngine_IsFalse() =>
        Three.Runs(Gamma, TestScope.For("alpha", "beta")).ShouldBeFalse();

    [Fact]
    public void Runs_All_IsTrueForEveryProject()
    {
        Three.Runs(Alpha, TestScope.All).ShouldBeTrue();
        Three.Runs(Gamma, TestScope.All).ShouldBeTrue();
        Three.Runs("Other", TestScope.All).ShouldBeTrue();
    }

    [Fact]
    public void Runs_UnlistedProject_IsTrue()
    {
        Three.Runs("Other", TestScope.None).ShouldBeTrue();
        Three.Runs("Other", TestScope.For("alpha")).ShouldBeTrue();
    }

    [Fact]
    public void Parse_ProjectLine_MapsTheProjectToItsEngine()
    {
        Three.Projects[Alpha].ShouldBe("alpha");
        Three.Projects[Gamma].ShouldBe("gamma");
        Three.ProjectFiles.ShouldBe(["tests/A/A.csproj", "tests/B/B.csproj", "tests/C/C.csproj"]);
    }

    [Fact]
    public void Matches_Star_CrossesSlashes() => TestScopes.Matches("*.md", "site/x.md").ShouldBeTrue();

    [Theory]
    [InlineData("a/*", "xa/b", false)]
    [InlineData("a", "ab", false)]
    [InlineData("a*c", "abbc", true)]
    [InlineData("a*c", "abcd", false)]
    public void Matches_Pattern_IsAnchoredAtBothEnds(string pattern, string path, bool matches) =>
        TestScopes.Matches(pattern, path).ShouldBe(matches);

    [Fact]
    public void Matches_OtherCharacters_AreLiteral()
    {
        TestScopes.Matches("a.b", "aXb").ShouldBeFalse();
        TestScopes.Matches("a?b", "aXb").ShouldBeFalse();
    }

    [Fact]
    public void Parse_CommentsAndBlankLines_AreIgnored()
    {
        var scopes = TestScopes.Parse("# a comment\n\n   \nengine alpha\r\nalpha a/*\r\n  # indented\n");

        scopes.Lines.ShouldBe([(TestScope.For("alpha"), "a/*")]);
    }

    // Each row is the fourth line, after the three engine lines.
    [Theory]
    [InlineData("engine")]
    [InlineData("engine delta epsilon")]
    [InlineData("engine Delta")]
    [InlineData("engine 1delta")]
    [InlineData("engine del-ta")]
    [InlineData("engine del_ta")]
    [InlineData("engine none")]
    [InlineData("engine all")]
    [InlineData("engine both")]
    [InlineData("engine engine")]
    [InlineData("engine project")]
    [InlineData("engine alpha")]
    [InlineData("project alpha")]
    [InlineData("project delta tests/X/X.csproj")]
    [InlineData("project alpha tests/X/X.csproj extra")]
    [InlineData("project all tests/X/X.csproj")]
    [InlineData("alpha")]
    [InlineData("alpha a/* b/*")]
    [InlineData("alpha,,beta a/*")]
    [InlineData("alpha, a/*")]
    [InlineData(",alpha a/*")]
    [InlineData("delta a/*")]
    [InlineData("alpha,alpha a/*")]
    [InlineData("alpha,none a/*")]
    [InlineData("all,alpha a/*")]
    [InlineData("sometimes a/*")]
    public void Parse_RefusedLine_ThrowsNamingTheLine(string line) =>
        Should.Throw<FormatException>(() => TestScopes.Parse(Engines + line + "\n")).Message.ShouldContain("line 4");

    [Fact]
    public void Parse_ProjectListedTwice_ThrowsNamingTheLine() =>
        Should
            .Throw<FormatException>(() =>
                TestScopes.Parse(Engines + "project alpha tests/X/X.csproj\nproject beta tests/Y/X.csproj\n")
            )
            .Message.ShouldContain("line 5");

    [Fact]
    public void Parse_EngineUsedAboveItsDeclaration_ThrowsNamingTheLine() =>
        Should
            .Throw<FormatException>(() => TestScopes.Parse("engine alpha\nbeta a/*\nengine beta\n"))
            .Message.ShouldContain("line 2");

    [Fact]
    public void Parse_Both_ThrowsSayingToWriteAll()
    {
        var message = Should.Throw<FormatException>(() => TestScopes.Parse(Engines + "both a/*\n")).Message;

        message.ShouldContain("line 4");
        message.ShouldContain("'all'", Case.Sensitive);
    }

    [Theory]
    [InlineData("?")]
    [InlineData("[")]
    [InlineData("]")]
    [InlineData("\\")]
    [InlineData("(")]
    [InlineData(")")]
    [InlineData("!")]
    [InlineData("+")]
    [InlineData("@")]
    public void Parse_PatternWithAGlobCharacter_ThrowsNamingTheLineAndTheCharacter(string character)
    {
        var message = Should
            .Throw<FormatException>(() => TestScopes.Parse($"engine alpha\nnone a/*\nalpha a{character}b\n"))
            .Message;

        message.ShouldContain("line 3");
        message.ShouldContain($"holds '{character}'");
    }
}
