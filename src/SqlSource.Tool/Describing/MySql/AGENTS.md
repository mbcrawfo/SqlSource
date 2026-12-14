# AGENTS.md - src/SqlSource.Tool/Describing/MySql

## What reaches the server

- **A user's text reaches the server only through `MySqlFamilyConnection.PrepareAsync`**, which prepares it with `CommandType.Text`, reads the answer and returns no command, so nothing can execute it ([what reaches the server](../../../../docs/architecture/mysql-describer.md#what-reaches-the-server)).  A prepare executes nothing; `SchemaOnly` and `EXPLAIN` do, and are never used.
- **Only `MySqlFamilyConnection.cs` makes a `MySqlCommand`**; `MySqlFamilyCommandsTests` holds it ([what reaches the server](../../../../docs/architecture/mysql-describer.md#what-reaches-the-server)).
- **Every command of the describer's own that carries a value is prepared, and none builds its text from a name**: unprepared, the driver writes the value into the SQL text, where a name out of the user's text, such as a derived table's alias, could end its string ([the connection](../../../../docs/architecture/mysql-describer.md#the-connection)).
- **Every prepare, and the disposal of a prepared own command, resets the session through `MySqlFamilyConnection.ResetAsync`**, which closes every statement, empties the driver's map of prepared texts, sets utf8mb4 again and bounds the lock wait again.  A reset that left the map would make a repeated text fail with `1243`, and on MySQL it puts back the server's global character set, which the driver does not follow ([the connection](../../../../docs/architecture/mysql-describer.md#the-connection)).

## The pin and the captures

- **`PreparedMetadata` is the only reflection on MySqlConnector, and moves with `PreparedMetadata.WrittenFor`**: a new version of the package means reading its members again, running both database projects, then moving the constant.  A member it cannot find is a bug, never "no columns" ([reflection](../../../../docs/architecture/mysql-describer.md#reflection-into-mysqlconnector)).
- **The records of `MySqlFamilyCalls.cs` are a contract with the captures**: a member is added, nullable, and none is renamed ([the calls](../../../../docs/architecture/mysql-describer.md#the-calls-and-their-records)).

## Errors and the driver's log

- **An error's text, id and help are chosen by its number, never by its message** ([errors](../../../../docs/architecture/mysql-describer.md#errors)): the message's words differ by engine, version and the server's language.
- **A number whose message names an account, a user or a host, in any form, has a fixed text in `ConnectionErrors` or the flavour, whether or not a describe was seen to meet it**, or the account reaches every capture and bundle ([errors](../../../../docs/architecture/mysql-describer.md#errors)).
- **A number one engine alone gives is a row of its flavour's `ServerErrors`, never an arm of `ConnectionErrors`**: the engines gave numbers past the shared ones to different errors ([errors](../../../../docs/architecture/mysql-describer.md#errors)).
- **MySqlConnector logs only through the session's data source and `MySqlConnectorRunLogger`'s allowlist, never through `MySqlConnectorLogManager.Provider`**, which is the process's and would mix parallel describes' logs ([events](../../../../docs/architecture/mysql-describer.md#events-and-the-drivers-log)).
- **A new MySqlConnector reads the allowlist's templates again beside `PreparedMetadata.WrittenFor`, then moves `MySqlConnectorRunLogger.WrittenFor`**: a template that gains the host, the account or the SQL text leaves the list ([events](../../../../docs/architecture/mysql-describer.md#events-and-the-drivers-log)).

## The describe

- **A declared type is never sent to the server, so `Statements/DeclaredType` is all that checks it**: a form it reads that the map cannot hold reaches the sidecar unchecked ([parameters](../../../../docs/architecture/mysql-describer.md#parameters)).
- **The nullability that `Columns/MySqlFamilyColumns` reads of the `NOT_NULL` flag is unsafe until the gates of unit 2-7 stand in front of it**: the flag is wrong for a computed column through an outer join and under MariaDB's `ROLLUP` ([columns](../../../../docs/architecture/mysql-describer.md#columns)).
- **A change to what the describer asks or answers records the fixtures of both engines again**, with `tools/record-fixtures.sh mysql` and `mariadb`, and raises no revision while the engines are dark ([fixtures](../../../../docs/architecture/mysql-describer.md#fixtures), [the describer revision](../../../../docs/architecture/sidecar-format.md#describer-revision)).
- **A decision event's name is added to `MySqlFamilyEvents.Decisions`, from the constant its writer uses, and nowhere else**: `DecisionEvents` is that list, and `replay` prints only its names.  `driver` is never one ([events](../../../../docs/architecture/mysql-describer.md#events-and-the-drivers-log)).

> Maintenance: this file names specific files, types and members.  If you rename, move, or remove them, update this file in the same commit.
