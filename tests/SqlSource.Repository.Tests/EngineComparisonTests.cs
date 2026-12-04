using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Shouldly;
using Xunit;

namespace SqlSource.Repository.Tests;

// The rule of src/AGENTS.md that a decision which differs by database engine is a switch, whose missing arm the
// analyzer reports, and never a comparison of a value with one member of DatabaseEngine or SqlDialect.  The source is
// read as syntax, with no compilation: a comment or a string literal is never a node, and the pattern of a switch
// expression's arm and the label of a case are neither of the two nodes that count as a comparison.
public sealed class EngineComparisonTests
{
    private static readonly string[] Folders = ["src/SqlSource", "src/SqlSource.Tool"];

    // The table of the dialects' rules and names.  Each comparison in them tells MySQL and MariaDB, the only dialects
    // with options and a server's version, from the rest.
    private static readonly string[] Exempt =
    [
        "src/SqlSource/Parsing/SqlDialectRules.cs",
        "src/SqlSource/Parsing/SqlDialectName.cs",
    ];

    private static readonly string[] Enums = ["DatabaseEngine", "SqlDialect"];

    [Fact]
    public void Source_OfTheGeneratorAndTheTool_ComparesNoEngineOrDialectOutsideASwitch()
    {
        var root = RepositoryRoot.Path();
        var matches = Folders
            .SelectMany(folder =>
                Directory.EnumerateFiles(RepositoryRoot.Path(folder), "*.cs", SearchOption.AllDirectories)
            )
            .Select(file => Path.GetRelativePath(root, file).Replace('\\', '/'))
            .Where(relative => !InBuildFolder(relative) && !Exempt.Contains(relative))
            .Order(StringComparer.Ordinal)
            .SelectMany(relative =>
                Find(File.ReadAllText(RepositoryRoot.Path(relative)))
                    .Select(match => $"{relative}({match.Line}): {match.Text}")
            )
            .ToList();

        matches.ShouldBeEmpty(
            "Compare no engine or dialect outside a switch: add an arm to the switch that decides it, so that a new "
                + "engine fails to compile."
        );
    }

    [Theory]
    [InlineData("x == DatabaseEngine.A")]
    [InlineData("SqlDialect.A != x")]
    [InlineData("x == (DatabaseEngine.A)")]
    [InlineData("x == Settings.DatabaseEngine.A")]
    [InlineData("x is SqlDialect.A")]
    [InlineData("x is not SqlDialect.A")]
    [InlineData("x is SqlDialect.A or SqlDialect.B")]
    [InlineData("x is not (SqlDialect.A or SqlDialect.B)")]
    [InlineData("x is { Dialect: SqlDialect.A }")]
    [InlineData("""x switch { _ when x == SqlDialect.A => 1, _ => 2 }""")]
    [InlineData("x.Equals(DatabaseEngine.A)")]
    [InlineData("DatabaseEngine.A.Equals(x)")]
    [InlineData("System.Collections.Generic.EqualityComparer<DatabaseEngine>.Default.Equals(x, DatabaseEngine.A)")]
    [InlineData("x switch { { Dialect: SqlDialect.A } => 1, _ => 2 }")]
    public void Find_EachShape_IsMatchedAndASwitchIsNot(string expression)
    {
        var source = $"class C {{ object M(object x) {{ return {expression}; }} }}";
        Find(source).Count().ShouldBe(1, expression);
    }

    [Fact]
    public void Find_ASwitchArmACaseLabelACommentAndAString_MatchesNothing()
    {
        var source = """
            class C
            {
                int M(object x)
                {
                    // x == SqlDialect.A
                    var s = "x == SqlDialect.A";
                    switch (x)
                    {
                        case DatabaseEngine.A:
                            return 0;
                    }

                    return x switch
                    {
                        SqlDialect.A => 1,
                        _ => 2,
                    };
                }
            }
            """;

        Find(source).ShouldBeEmpty();
    }

    internal static IEnumerable<(int Line, string Text)> Find(string source)
    {
        var tree = CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Preview));
        foreach (var node in tree.GetRoot().DescendantNodes())
        {
            if (IsComparison(node))
            {
                yield return (node.GetLocation().GetLineSpan().StartLinePosition.Line + 1, node.ToString());
            }
        }
    }

    private static bool IsComparison(SyntaxNode node) =>
        node switch
        {
            // Roslyn parses `x is SqlDialect.A`, a name after is, as a qualified type name.
            BinaryExpressionSyntax binary
                when binary.Kind()
                    is SyntaxKind.EqualsExpression
                        or SyntaxKind.NotEqualsExpression
                        or SyntaxKind.IsExpression => IsMember(binary.Left) || IsMember(binary.Right),
            IsPatternExpressionSyntax pattern => pattern.Pattern.DescendantNodesAndSelf().Any(IsMember),
            // engine.Equals(DatabaseEngine.A), and a comparer's Equals(engine, DatabaseEngine.A).
            InvocationExpressionSyntax invocation => IsEqualsCall(invocation),
            // A property pattern in a switch's arm, { Dialect: SqlDialect.A }, which tests a property of another type
            // and so is no switch over the enum.  Inside an is, the is counts it.
            SubpatternSyntax subpattern => !subpattern
                .Ancestors()
                .Any(static ancestor => ancestor is IsPatternExpressionSyntax)
                && subpattern.Pattern.DescendantNodesAndSelf().Any(IsMember),
            _ => false,
        };

    // A member of one of the two enums: the identifier on the left of the access, or the rightmost name of its left
    // side, is the enum's name.  Parentheses of an operand are removed.
    private static bool IsMember(SyntaxNode node)
    {
        while (node is ParenthesizedExpressionSyntax parenthesized)
        {
            node = parenthesized.Expression;
        }

        // The parser reads `is SqlDialect.A` as a qualified type name, since it cannot tell a type from a constant.
        var (left, isAccess) = node switch
        {
            MemberAccessExpressionSyntax access => (access.Expression, true),
            QualifiedNameSyntax qualified => (qualified.Left, true),
            _ => (node, false),
        };

        return isAccess
            && left switch
            {
                IdentifierNameSyntax identifier => Enums.Contains(identifier.Identifier.ValueText),
                MemberAccessExpressionSyntax inner => Enums.Contains(inner.Name.Identifier.ValueText),
                QualifiedNameSyntax inner => Enums.Contains(inner.Right.Identifier.ValueText),
                _ => false,
            };
    }

    private static bool IsEqualsCall(InvocationExpressionSyntax invocation) =>
        invocation.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Equals" } access
        && (
            IsMember(access.Expression)
            || invocation.ArgumentList.Arguments.Any(argument => IsMember(argument.Expression))
        );

    private static bool InBuildFolder(string relative) => relative.Split('/').Any(part => part is "bin" or "obj");
}
