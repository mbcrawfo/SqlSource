using System.Data.Common;
using DotNet.Testcontainers.Containers;
using MySqlBuilder = Testcontainers.MySql.MySqlBuilder;

namespace SqlSource.DatabaseTests.TestHarness;

// One MySQL for every test of the project's collection, which the project's subclass supplies with its driver's
// factory, its image and its databases.
public abstract class MySqlContainer(DbProviderFactory factory, string image) : MySqlFamilyContainer(factory, image)
{
    private protected sealed override EngineImage Engine => EngineImage.MySql;

    private protected sealed override EndToEndEngine Files => EndToEndEngine.MySql;

    private protected sealed override string PinnedTag => MySqlFamilyVersion.MySqlTag;

    private protected sealed override bool ServesMariaDb => false;

    // As root, since a fixture creates databases and later tests create users.  The image runs with the binary log
    // on, where CREATE FUNCTION fails without a characteristic unless functions' creators are trusted; a server
    // option, not SET GLOBAL, so that a script gives `docker run` the same text.  Character set, collation, sql_mode
    // and TLS stay the image's.
    private protected sealed override IDatabaseContainer Build(string image) =>
        new MySqlBuilder(image).WithUsername("root").WithCommand("--log-bin-trust-function-creators=1").Build();
}
