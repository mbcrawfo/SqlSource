using System.Data.Common;
using SqlSource;

namespace SqlServerExamples.Repository;

// A repository that borrows its connection: the attribute marks the property, and each method of
// ShipmentRepository.sql runs on it and leaves it open.  Under the file's open-connection=off a method throws
// InvalidOperationException when the connection is not open, where it would otherwise open it and close it again.
// See site/reference/repository-connections.md#repository-connection.
[SqlSourceGenerate]
public sealed partial class ShipmentRepository(DbConnection connection)
{
    [SqlSourceConnection]
    public DbConnection Connection { get; } = connection;
}
