using System.Linq;
using Shouldly;
using Xunit;

namespace SqlSource.Repository.Tests.Validation;

// A test that reads every script passes when the listing holds none.
public sealed class RepositoryScriptsTests
{
    [Fact]
    public void All_OfTheRepository_HasTheScriptsOfTheRootAndOfAFolder()
    {
        var scripts = RepositoryScripts.All().ToList();

        scripts.ShouldContain("pre-commit-validation.sh");
        scripts.ShouldContain("tools/check-package-install.sh");
        scripts.ShouldContain("tools/platform.sh");
    }
}
