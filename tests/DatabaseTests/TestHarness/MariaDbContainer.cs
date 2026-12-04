using System.Data.Common;
using DotNet.Testcontainers.Containers;
using MariaDbBuilder = Testcontainers.MariaDb.MariaDbBuilder;

namespace SqlSource.DatabaseTests.TestHarness;

// One MariaDB for every test of the project's collection, which the project's subclass supplies with its driver's
// factory, its image and its databases.
public abstract class MariaDbContainer(DbProviderFactory factory, string image) : MySqlFamilyContainer(factory, image)
{
    private protected sealed override EngineImage Engine => EngineImage.MariaDb;

    private protected sealed override EndToEndEngine Files => EndToEndEngine.MariaDb;

    private protected sealed override string PinnedTag => MySqlFamilyVersion.MariaDbTag;

    private protected sealed override bool ServesMariaDb => true;

    // As root, since a fixture creates databases and later tests create users.  MariaDB's images run with no binary
    // log, so CREATE FUNCTION needs no option.  Character set, collation, sql_mode and TLS stay the image's.
    private protected sealed override IDatabaseContainer Build(string image) =>
        new MariaDbBuilder(image).WithUsername("root").Build();
}
