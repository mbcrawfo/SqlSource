using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace SqlSource.Repository;

// tools/test-scopes.txt, read the same way by the tests and by pre-commit-validation.sh, and in one pass by both.  Its
// `engine` lines declare the engines, a `project` line names a container project and the one engine that runs it, and
// every other line sorts the paths of the repository into a scope: none, all, or a list of declared engines.  The
// first scope line that matches a path decides it, and a path that none matches is all.  A pattern holds `*`, which
// matches any run of characters, `/` included, and every other character is literal: `?`, the brackets, `\`, the
// parentheses, `!`, `+` and `@` are refused, since bash would read them as glob characters, escapes or, from bash 4.1,
// extended glob operators, and the two readers would disagree.  No engine's name is written here: the file's lines
// are the only place that holds them.
public sealed class TestScopes
{
    // The prefix of every database project's assembly name: tests/DatabaseTests/Directory.Build.props gives each
    // project of that folder its assembly name from its project file's name under this prefix, and a project line
    // names the project file, so the two agree by construction.  RunningProjectTests of each project fails when they
    // do not.
    public const string AssemblyPrefix = "SqlSource.DatabaseTests.";

    // The assembly name of the project file: its name without the extension under the prefix.
    public static string ProjectOf(string projectFile) =>
        AssemblyPrefix + Path.GetFileNameWithoutExtension(projectFile);

    private static readonly Lazy<TestScopes> RepositoryFile = new(() =>
        Parse(File.ReadAllText(RepositoryRoot.ScopesFile))
    );

    // The characters that bash would read as glob characters, escapes or extended glob operators.
    private static readonly SearchValues<char> RefusedCharacters = SearchValues.Create("?[]\\()!+@");

    // The words of the grammar, which no engine may take: none and all are scopes, both was one, and engine and
    // project begin lines.
    private static readonly string[] ReservedNames = ["none", "all", "both", "engine", "project"];

    // An engine's name: a lower-case letter, then lower-case letters and digits, since pre-commit-validation.sh builds
    // the names of its variables from it.
    private static readonly Regex EngineName = new("^[a-z][a-z0-9]*\\z", RegexOptions.NonBacktracking);

    // Compiled once for each pattern, since a test asks about every pattern of the file for every file of the
    // repository.
    private static readonly ConcurrentDictionary<string, Regex> Matchers = new(StringComparer.Ordinal);

    private readonly List<string> _engines = [];
    private readonly List<(TestScope Scope, string Pattern, Regex Matcher)> _lines = [];
    private readonly List<(TestScope Scope, string Pattern)> _patterns = [];
    private readonly Dictionary<string, string> _projects = [];
    private readonly List<string> _projectFiles = [];

    private TestScopes() { }

    public static TestScopes Repository => RepositoryFile.Value;

    // The declared engines, in the order of their lines.
    public IReadOnlyList<string> Engines => _engines;

    public IReadOnlyList<(TestScope Scope, string Pattern)> Lines => _patterns;

    // The assembly name of a project, the file name of its .csproj without the extension under AssemblyPrefix, and
    // the engine that runs it.
    public IReadOnlyDictionary<string, string> Projects => _projects;

    public IReadOnlyList<string> ProjectFiles => _projectFiles;

    public static TestScopes Parse(string text)
    {
        var scopes = new TestScopes();
        var lines = text.Split('\n');
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index].Trim();
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            var words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            switch (words[0])
            {
                case "engine":
                    scopes.AddEngine(words, index + 1);
                    break;
                case "project":
                    scopes.AddProject(words, index + 1);
                    break;
                default:
                    scopes.AddLine(words, index + 1);
                    break;
            }
        }

        return scopes;
    }

    public static bool Matches(string pattern, string path) => Matcher(pattern).IsMatch(path);

    public TestScope Of(string relativePath)
    {
        var path = relativePath.Replace('\\', '/');
        foreach (var (scope, _, matcher) in _lines)
        {
            if (matcher.IsMatch(path))
            {
                return scope;
            }
        }

        return TestScope.All;
    }

    // A project that the file does not list always runs, as does one whose engine the scope includes.
    public bool Runs(string project, TestScope scope) =>
        !_projects.TryGetValue(project, out var engine) || scope.Includes(engine);

    // \z and not $, which also matches before a final newline.  The patterns hold no group or backreference, so the
    // engine that never backtracks reads them the same, in a time that grows only with the path.
    private static Regex Matcher(string pattern) =>
        Matchers.GetOrAdd(
            pattern,
            static pattern =>
                new(
                    "^" + Regex.Escape(pattern).Replace("\\*", ".*", StringComparison.Ordinal) + "\\z",
                    RegexOptions.Singleline | RegexOptions.NonBacktracking
                )
        );

    private static FormatException Refused(int lineNumber, string reason) =>
        new($"Test scopes line {lineNumber}: {reason}");

    private void AddEngine(string[] words, int lineNumber)
    {
        if (words.Length != 2)
        {
            throw Refused(lineNumber, "expected 'engine <name>'.");
        }

        var name = words[1];
        if (!EngineName.IsMatch(name))
        {
            throw Refused(
                lineNumber,
                $"'{name}' is no engine name, which is a lower-case letter, then lower-case letters and digits."
            );
        }

        if (ReservedNames.Contains(name, StringComparer.Ordinal))
        {
            throw Refused(lineNumber, $"'{name}' is a word of the file, and no engine may take it.");
        }

        if (_engines.Contains(name, StringComparer.Ordinal))
        {
            throw Refused(lineNumber, $"the engine '{name}' is already declared.");
        }

        _engines.Add(name);
    }

    private void AddProject(string[] words, int lineNumber)
    {
        if (words.Length != 3)
        {
            throw Refused(lineNumber, "expected 'project <engine> <path>'.");
        }

        if (!_engines.Contains(words[1], StringComparer.Ordinal))
        {
            throw Refused(lineNumber, $"'{words[1]}' is not an engine declared above.");
        }

        var name = ProjectOf(words[2]);
        if (!_projects.TryAdd(name, words[1]))
        {
            throw Refused(lineNumber, $"the project '{name}' is already listed.");
        }

        _projectFiles.Add(words[2]);
    }

    private void AddLine(string[] words, int lineNumber)
    {
        if (words.Length != 2)
        {
            throw Refused(lineNumber, "expected '<scope> <pattern>'.");
        }

        var scope = ScopeOf(words[0], lineNumber);
        var refused = words[1].AsSpan().IndexOfAny(RefusedCharacters);
        if (refused >= 0)
        {
            throw Refused(
                lineNumber,
                $"'{words[1]}' holds '{words[1][refused]}', and only '*' is special in a pattern."
            );
        }

        _lines.Add((scope, words[1], Matcher(words[1])));
        _patterns.Add((scope, words[1]));
    }

    // none, all, or a list of engines declared above, joined by commas with no space, put in the order of the engine
    // lines so that one set of engines is one scope.
    private TestScope ScopeOf(string word, int lineNumber)
    {
        if (word == "none")
        {
            return TestScope.None;
        }

        if (word == "all")
        {
            return TestScope.All;
        }

        if (word == "both")
        {
            throw Refused(lineNumber, "'both' is no scope; write 'all' for every engine.");
        }

        var names = word.Split(',');
        foreach (var name in names)
        {
            if (name.Length == 0)
            {
                throw Refused(lineNumber, $"'{word}' has an empty item.");
            }

            if (name is "none" or "all")
            {
                throw Refused(lineNumber, $"'{word}' holds '{name}', which is a scope of its own and no engine.");
            }

            if (!_engines.Contains(name, StringComparer.Ordinal))
            {
                throw Refused(
                    lineNumber,
                    $"'{name}' is not none, all or an engine declared above, so the line is not '<scope> <pattern>'."
                );
            }
        }

        if (names.Distinct(StringComparer.Ordinal).Count() != names.Length)
        {
            throw Refused(lineNumber, $"'{word}' names an engine twice.");
        }

        return TestScope.For([.. _engines.Where(engine => names.Contains(engine, StringComparer.Ordinal))]);
    }
}
