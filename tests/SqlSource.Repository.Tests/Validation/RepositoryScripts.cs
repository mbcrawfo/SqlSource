using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SqlSource.Repository.Tests.Validation;

/// <summary>
/// The shell scripts of the repository, by their paths from its root, with <c>/</c> between folders.
/// </summary>
internal static class RepositoryScripts
{
    private const string AgentWorktrees = ".claude/worktrees";

    // Folders that hold output, tooling state or another tool's files, and no script of the repository.
    private static readonly string[] SkippedFolders =
    [
        ".git",
        "bin",
        "obj",
        "TestResults",
        "artifacts",
        ".venv",
        ".superpowers",
        "node_modules",
    ];

    public static IEnumerable<string> All()
    {
        var root = new DirectoryInfo(RepositoryRoot.Path());
        var pending = new Stack<DirectoryInfo>([root]);
        while (pending.Count > 0)
        {
            var folder = pending.Pop();
            foreach (var file in folder.EnumerateFiles("*.sh"))
            {
                yield return RelativePath(root, file.FullName);
            }

            foreach (var child in folder.EnumerateDirectories())
            {
                if (
                    !SkippedFolders.Contains(child.Name, StringComparer.Ordinal)
                    && RelativePath(root, child.FullName) != AgentWorktrees
                )
                {
                    pending.Push(child);
                }
            }
        }
    }

    private static string RelativePath(DirectoryInfo root, string path) =>
        Path.GetRelativePath(root.FullName, path).Replace('\\', '/');
}
