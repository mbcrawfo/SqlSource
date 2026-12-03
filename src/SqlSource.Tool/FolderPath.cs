using System.IO;

namespace SqlSource.Tool;

/// <summary>
/// The one form of a folder's path that the tool compares and walks up: full, with no separator at its end.
/// </summary>
internal static class FolderPath
{
    /// <summary>
    /// The full path of <paramref name="folder" />, from the current directory when it is relative, without a final
    /// separator, so that <c>Path.GetDirectoryName</c> gives the folder above it and a root stays a root.
    /// </summary>
    public static string Normalize(string folder) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
}
