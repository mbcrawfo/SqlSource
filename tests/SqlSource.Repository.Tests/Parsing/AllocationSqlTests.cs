using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Shouldly;
using SqlSource.Generation.Emitting;
using SqlSource.Parsing;
using SqlSource.Parsing.Tokens;
using Xunit;

namespace SqlSource.Repository.Tests.Parsing;

// The hand-written SQL of the allocation tests of tests/DatabaseTests/QueryMethodAllocation, held to the text that the
// generator keeps of each query that its SqlOf attribute names, since each hand-written method must send what the
// generated method it is measured against sends.  Only the nightly jobs run that project, so the check is here, where
// the pull request that reformats a linked query fails.  The project's source is read, not compiled: a test project
// compiles no file of another.
public sealed class AllocationSqlTests
{
    private const string Attribute = "SqlOf";

    private static readonly string Project = RepositoryRoot.Path("tests", "DatabaseTests", "QueryMethodAllocation");

    // Each hand-written SQL constant of the project, as the file and the constant's name, "Postgres/X.cs:NameSql".
    public static TheoryData<string> Constants => [.. SqlConstants().Select(static constant => constant.Id)];

    [Theory]
    [MemberData(nameof(Constants))]
    public void Constant_OfEachQueryItNames_IsTheKeptTextOfTheQuery(string id)
    {
        var constant = SqlConstants().Single(constant => constant.Id == id);
        var arguments = AttributeArguments(constant.Field);
        arguments.Count.ShouldBeGreaterThan(1, $"{id} names no query: give it [{Attribute}(path, queries)].");
        var value =
            ValueOf(constant.Field.Declaration.Variables.Single().Initializer!.Value)
            ?? throw new ShouldAssertException($"{id} is not a string literal or a sum of them.");

        var path = Path.GetFullPath(Path.Combine(Project, arguments[0]));
        var result = SqlFileParser.Parse(File.ReadAllText(path), Path.GetFileName(path), DialectOf(constant.File));
        result.Errors.ShouldBeEmpty();
        foreach (var query in arguments.Skip(1))
        {
            var block = result
                .Blocks.SingleOrDefault(block => block.Name == query)
                .ShouldNotBeNull($"{arguments[0]} has no query {query}.");
            block.Segments.Select(static segment => segment.Kind).ShouldBe([SqlSegmentKind.Literal]);
            value.ShouldBe(MethodWriter.GetSql(block.Segments), $"{id} against {query} of {arguments[0]}");
        }
    }

    // A theory with no rows fails, but one whose constants all lost their names would still read some.
    [Fact]
    public void SqlConstants_OfTheProject_EachNameTheirQueries() =>
        SqlConstants()
            .Where(static constant => AttributeArguments(constant.Field).Count < 2)
            .Select(static constant => constant.Id)
            .ShouldBeEmpty();

    // The constants whose name ends in Sql, of every .cs file of the project but its build output.
    private static IEnumerable<(string Id, string File, FieldDeclarationSyntax Field)> SqlConstants() =>
        Directory
            .EnumerateFiles(Project, "*.cs", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(Project, file).Replace('\\', '/'))
            .Where(static file => !file.StartsWith("bin/", StringComparison.Ordinal))
            .Where(static file => !file.StartsWith("obj/", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .SelectMany(file =>
                CSharpSyntaxTree
                    .ParseText(File.ReadAllText(Path.Combine(Project, file)))
                    .GetRoot()
                    .DescendantNodes()
                    .OfType<FieldDeclarationSyntax>()
                    .Where(static field => field.Modifiers.Any(SyntaxKind.ConstKeyword))
                    .Select(field => (file, field))
            )
            .Where(static pair =>
                pair.field.Declaration.Variables.Single().Identifier.ValueText.EndsWith("Sql", StringComparison.Ordinal)
            )
            .Select(static pair =>
                ($"{pair.file}:{pair.field.Declaration.Variables.Single().Identifier.ValueText}", pair.file, pair.field)
            );

    // The string arguments of the constant's SqlOf, the path then the queries, or none when it has no SqlOf.
    private static List<string> AttributeArguments(FieldDeclarationSyntax field) =>
        [
            .. field
                .AttributeLists.SelectMany(static list => list.Attributes)
                .Where(static attribute => attribute.Name.ToString() is Attribute or Attribute + "Attribute")
                .SelectMany(static attribute => attribute.ArgumentList?.Arguments ?? [])
                .Select(static argument => ValueOf(argument.Expression) ?? argument.ToString()),
        ];

    // The value of a string literal or of a sum of them, or null for anything else.
    private static string? ValueOf(ExpressionSyntax expression) =>
        expression switch
        {
            LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.StringLiteralExpression) => literal
                .Token
                .ValueText,
            BinaryExpressionSyntax sum when sum.IsKind(SyntaxKind.AddExpression) => ValueOf(sum.Left) is { } left
            && ValueOf(sum.Right) is { } right
                ? left + right
                : null,
            ParenthesizedExpressionSyntax parenthesized => ValueOf(parenthesized.Expression),
            _ => null,
        };

    // Each engine's folder of the project holds its own tests, whose end-to-end projects set the engine's dialect.
    private static SqlDialect DialectOf(string file) =>
        file.Split('/')[0] switch
        {
            "Postgres" => SqlDialect.PostgreSql,
            "SqlServer" => SqlDialect.SqlServer,
            _ => throw new ArgumentException($"{file} is in no engine's folder.", nameof(file)),
        };
}
