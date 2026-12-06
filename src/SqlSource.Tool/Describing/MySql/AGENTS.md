# AGENTS.md - src/SqlSource.Tool/Describing/MySql

## What reaches the server

- **A user's text reaches the server only through `MySqlFamilyConnection.PrepareAsync`**, which prepares it with `CommandType.Text`, reads the answer and returns no command, so nothing can execute it ([the host](../../../../docs/architecture/tool.md#the-host)).  A prepare executes nothing; `SchemaOnly` and `EXPLAIN` do, and are never used.
- **Only `MySqlFamilyConnection.cs` makes a `MySqlCommand`**; `MySqlFamilyCommandsTests` holds it.
- **Every command of the describer's own that carries a value is prepared, and none builds its text from a name**: unprepared, the driver writes the value into the SQL text, where a name out of the user's text, such as a derived table's alias, could end its string.
- **Every prepare, and the disposal of a prepared own command, resets the session through `MySqlFamilyConnection.ResetAsync`**, which closes every statement, empties the driver's map of prepared texts, sets utf8mb4 again and bounds the lock wait again.  A reset that left the map would make a repeated text fail with `1243`, and on MySQL it puts back the server's global character set, which the driver does not follow.

## The pin and the captures

- **`PreparedMetadata` is the only reflection on MySqlConnector, and moves with `PreparedMetadata.WrittenFor`**: a new version of the package means reading its members again, running both database projects, then moving the constant.  A member it cannot find is a bug, never "no columns".
- **The records of `MySqlFamilyCalls.cs` are a contract with the captures**: a member is added, nullable, and none is renamed.

> Maintenance: this file names specific files, types and members.  If you rename, move, or remove them, update this file in the same commit.
