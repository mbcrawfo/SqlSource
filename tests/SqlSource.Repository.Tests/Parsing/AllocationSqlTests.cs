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
using SqlSource.Settings;
using SqlSource.SettingsFiles;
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

    private static readonly string[] ProjectFolder = ["tests", "DatabaseTests", "QueryMethodAllocation"];

    private static readonly string Project = RepositoryRoot.Path(ProjectFolder);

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
            ConstantValueOf(constant.Field)
            ?? throw new ShouldAssertException($"{id} is not a const of a string literal or a sum of them.");

        var path = RepositoryRoot.Path([.. ProjectFolder, arguments[0]]);
        var text = File.ReadAllText(path);
        var chain = SettingsChainOf(path);
        foreach (var query in arguments.Skip(1))
        {
            value.ShouldBe(
                SentSql(text, Path.GetFileName(path), DialectOf(constant.File), chain, query),
                $"{id} against {query} of {arguments[0]}"
            );
        }
    }

    // keep-comments, by the query's marker or by a settings file of its chain, makes the generator send the query's
    // comments, so the constant must hold them.
    [Theory]
    [InlineData(false, false, "SELECT\n    id\nFROM t;")]
    [InlineData(true, false, "SELECT\n    -- the id\n    id\nFROM t;")]
    [InlineData(false, true, "SELECT\n    -- the id\n    id\nFROM t;")]
    public void SentSql_KeepCommentsByMarkerOrSettingsFile_IsTheFormTheGeneratorSends(
        bool marker,
        bool settingsFile,
        string sent
    )
    {
        var text =
            $"-- name: Q\n{(marker ? "-- generator: keep-comments\n" : "")}SELECT\n    -- the id\n    id\nFROM t;\n";
        var chain = settingsFile
            ? SettingsFileReader
                .Read( /*lang=json,strict*/
                    """{ "generatorParameters": ["keep-comments"] }""",
                    SettingPlace.OfSettingsFile("sqlsource.json", 0)
                )
                .Level
            : SettingsLevel.None;

        SentSql(text, "Q.sql", SqlDialect.PostgreSql, chain, "Q").ShouldBe(sent);
    }

    // A field whose name ends in Sql is a hand-written SQL constant whatever its modifiers, so a static readonly one is
    // found, and fails, rather than left out.
    [Fact]
    public void ConstantValueOf_EachSqlField_IsTheValueOfAConstAlone()
    {
        const string Source = """
            class C
            {
                const string ASql = "SELECT " + "1;";
                static readonly string BSql = "SELECT 2;";
                const string Other = "SELECT 3;";
            }
            """;

        SqlFieldsOf(Source)
            .Select(static field => (field.Declaration.Variables.Single().Identifier.ValueText, ConstantValueOf(field)))
            .ShouldBe([("ASql", "SELECT 1;"), ("BSql", null)]);
    }

    // The text that the generator's method sends for the query: parsed under the dialect, with the comments when
    // keep-comments is on for it by its markers over the chain of its settings files, as MethodPlanner chooses.
    private static string SentSql(string text, string fileName, SqlDialect dialect, SettingsLevel chain, string query)
    {
        var result = SqlFileParser.Parse(
            text,
            fileName,
            UnreleasedEngines.Off,
            dialect,
            commentsWanted: chain.KeepsComments
        );
        result.Errors.ShouldBeEmpty();
        var block = result
            .Blocks.SingleOrDefault(block => block.Name == query)
            .ShouldNotBeNull($"{fileName} has no query {query}.");
        var segments = block.Markers.Over(chain).KeepsComments ? block.KeptSegments ?? block.Segments : block.Segments;
        segments.Select(static segment => segment.Kind).ShouldBe([SqlSegmentKind.Literal]);
        return MethodWriter.GetSql(segments);
    }

    // A theory with no rows fails, but one whose constants all lost their names would still read some.
    [Fact]
    public void SqlConstants_OfTheProject_EachNameTheirQueries() =>
        SqlConstants()
            .Where(static constant => AttributeArguments(constant.Field).Count < 2)
            .Select(static constant => constant.Id)
            .ShouldBeEmpty();

    // The settings of the settings files from the folder of the file up, each over those above it, to the first that
    // stops the chain.  The project sets no generator parameter of its own, so with the markers they are the query's.
    private static SettingsLevel SettingsChainOf(string file)
    {
        var parts = Path.GetRelativePath(RepositoryRoot.Path(), Path.GetDirectoryName(file)!)
            .Replace('\\', '/')
            .Split('/');
        var chain = new List<SettingsLevel>();
        for (var depth = parts.Length; depth >= 0; depth--)
        {
            var path = RepositoryRoot.Path([.. parts[..depth], SettingsFile.FileName]);
            if (!File.Exists(path))
            {
                continue;
            }

            var read = SettingsFileReader.Read(File.ReadAllText(path), SettingPlace.OfSettingsFile(path, depth));
            read.Errors.ShouldBeEmpty();
            chain.Add(read.Level);
            if (read.Root == true)
            {
                break;
            }
        }

        return chain.AsEnumerable().Reverse().Aggregate(SettingsLevel.None, static (above, level) => level.Over(above));
    }

    // The fields whose name ends in Sql, of every .cs file of the project but its build output.
    private static IEnumerable<(string Id, string File, FieldDeclarationSyntax Field)> SqlConstants() =>
        Directory
            .EnumerateFiles(Project, "*.cs", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(Project, file).Replace('\\', '/'))
            .Where(static file => !file.StartsWith("bin/", StringComparison.Ordinal))
            .Where(static file => !file.StartsWith("obj/", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .SelectMany(file =>
                SqlFieldsOf(File.ReadAllText(Path.Combine(Project, file))).Select(field => (file, field))
            )
            .Select(static pair =>
                ($"{pair.file}:{pair.field.Declaration.Variables.Single().Identifier.ValueText}", pair.file, pair.field)
            );

    // The fields of the source whose name ends in Sql, whatever their modifiers.
    private static IEnumerable<FieldDeclarationSyntax> SqlFieldsOf(string source) =>
        CSharpSyntaxTree
            .ParseText(source)
            .GetRoot()
            .DescendantNodes()
            .OfType<FieldDeclarationSyntax>()
            .Where(static field =>
                field.Declaration.Variables.Single().Identifier.ValueText.EndsWith("Sql", StringComparison.Ordinal)
            );

    // The value of a const field of a string literal or a sum of them, or null for any other field.
    private static string? ConstantValueOf(FieldDeclarationSyntax field) =>
        field.Modifiers.Any(SyntaxKind.ConstKeyword)
        && field.Declaration.Variables.Single().Initializer is { } initializer
            ? ValueOf(initializer.Value)
            : null;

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
