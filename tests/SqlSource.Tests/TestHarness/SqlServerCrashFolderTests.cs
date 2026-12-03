using System;
using System.IO;
using Shouldly;
using SqlSource.DatabaseTests.TestHarness;
using Xunit;

namespace SqlSource.Tests.TestHarness;

// The folder of SQL Server's crashes that the workflow's variable names.  It sets the variable on the test process.
[Collection(nameof(ChangesTheEnvironment))]
public sealed class SqlServerCrashFolderTests
{
    [Fact]
    public void CrashFolder_VariableSet_IsTheFolderItNames()
    {
        var crashes = Path.Combine(Path.GetTempPath(), $"sqlserver-crash-folder-tests-{Guid.NewGuid():N}");
        var was = Environment.GetEnvironmentVariable(SqlServerStart.CrashesVariable);
        try
        {
            Environment.SetEnvironmentVariable(SqlServerStart.CrashesVariable, crashes);
            SqlServerStart.CrashFolder.ShouldBe(crashes);
        }
        finally
        {
            Environment.SetEnvironmentVariable(SqlServerStart.CrashesVariable, was);
        }
    }
}
