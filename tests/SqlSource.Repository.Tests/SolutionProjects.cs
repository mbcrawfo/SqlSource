using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace SqlSource.Repository.Tests;

// The test projects of SqlSource.slnx, which CiTestProjectsTests holds against the workflows and TestScopesFileTests
// against the project lines of tools/test-scopes.txt.
internal static class SolutionProjects
{
    // The project file of each project of the solution under tests/ that references xunit.v3: the libraries the test
    // projects share reference only its parts.
    public static List<string> TestProjectFiles() =>
        [
            .. XDocument
                .Load(RepositoryRoot.Path("SqlSource.slnx"))
                .Descendants("Project")
                .Select(project => (string)project.Attribute("Path")!)
                .Where(path => path.StartsWith("tests/", StringComparison.Ordinal))
                .Where(path =>
                    XDocument
                        .Load(RepositoryRoot.Path(path))
                        .Descendants()
                        .Any(item =>
                            item.Name.LocalName == "PackageReference"
                            && (string?)item.Attribute("Include") == "xunit.v3"
                        )
                ),
        ];
}
