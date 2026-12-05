using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.CodeAnalysis;

namespace SqlSource.Testing.Generator;

// The reference to MySqlConnector, the driver of MySQL and MariaDB, for its probe and for the code a query of either
// engine generates.  The real driver is the package that this library downloads and does not reference: it is read as
// metadata from the NuGet folder, whose path the assembly records, and never loaded.
//
// The version of Downloaded is that of the PackageDownload item of SqlSource.Testing.csproj: a mismatch builds and
// fails only when a test runs.
//
// Like the other files of this folder, it stays within Roslyn 4.14.0, since tests/SqlSource.Tests.RoslynFloor
// references this library.
internal static class MySqlConnectorReferences
{
    public static MetadataReference MySqlConnector3 { get; } = Downloaded("3.0.0");

    // The driver's assembly for .NET 8 in the package of the version.
    private static PortableExecutableReference Downloaded(string version)
    {
        var root = typeof(MySqlConnectorReferences)
            .Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "NuGetPackageRoot")
            .Value!;
        return MetadataReference.CreateFromFile(
            Path.Combine(root, "mysqlconnector", version, "lib", "net8.0", "MySqlConnector.dll")
        );
    }
}
