using System;
using SqlSource.Snapshot;
using SqlSource.Tool.Describing.Capture;
using SqlSource.Tool.Describing.MySql;
using Xunit;

namespace SqlSource.Tool.Tests;

// What a server of MySQL's family would answer, written by a test: a capture of "open", answered as the test gives.
// The settings are those of the findings' images, whose session and global sql_mode are the same.
internal static class MySqlFamilyScript
{
    public const string Database = "app";

    // The driver's version as "open" answers it.
    public const string DriverVersion = "3.0.0";

    // The default sql_mode of MySQL 8.4 and 9.7.
    public const string MySqlModes =
        "ONLY_FULL_GROUP_BY,STRICT_TRANS_TABLES,NO_ZERO_IN_DATE,NO_ZERO_DATE,ERROR_FOR_DIVISION_BY_ZERO,"
        + "NO_ENGINE_SUBSTITUTION";

    // The default sql_mode of MariaDB 10.11 to 12.3.
    public const string MariaDbModes =
        "STRICT_TRANS_TABLES,ERROR_FOR_DIVISION_BY_ZERO,NO_AUTO_CREATE_USER,NO_ENGINE_SUBSTITUTION";

    // The default collation_connection of MySQL.
    public const string MySqlCollation = "utf8mb4_0900_ai_ci";

    // The default collation_connection of MariaDB from 11.4.
    public const string MariaDbCollation = "utf8mb4_uca1400_ai_ci";

    // What "open" answers for MySQL 8.4 with its default settings, in the database app, without NoBackslashEscapes.
    public static MySqlFamilyOpenAnswer MySqlOpened { get; } =
        new("8.4.13", DriverVersion, Settings(MySqlModes, MySqlModes, MySqlCollation), Database, false, null);

    // The same for MariaDB 12.3.
    public static MySqlFamilyOpenAnswer MariaDbOpened { get; } =
        new(
            "12.3.4-MariaDB-ubu2404",
            DriverVersion,
            Settings(MariaDbModes, MariaDbModes, MariaDbCollation),
            Database,
            false,
            null
        );

    // The canonical name of each engine of the family, the row of a theory over both: MySqlFlavour is internal, so a
    // public theory cannot take it.
    public static TheoryData<string> Engines { get; } = new(SidecarValues.Engine.MySql, SidecarValues.Engine.MariaDb);

    // The flavour of an engine of Engines.
    public static MySqlFlavour FlavourOf(string engine) =>
        engine switch
        {
            SidecarValues.Engine.MySql => MySqlFlavour.MySql,
            SidecarValues.Engine.MariaDb => MySqlFlavour.MariaDb,
            _ => throw new ArgumentOutOfRangeException(nameof(engine), engine, "Not an engine of MySQL's family."),
        };

    // What "open" answers for a server of the flavour with its default settings.
    public static MySqlFamilyOpenAnswer Opened(MySqlFlavour flavour) =>
        flavour == MySqlFlavour.MySql ? MySqlOpened : MariaDbOpened;

    // The three settings of "open", in its order.
    public static MySqlFamilySetting[] Settings(string session, string global, string collation) =>
        [
            new MySqlFamilySetting("sql_mode", session),
            new MySqlFamilySetting("GLOBAL.sql_mode", global),
            new MySqlFamilySetting("collation_connection", collation),
        ];

    // A capture of "open", answered as the test gives, then of each later call given, for a test of what the session
    // makes of them.
    public static ReplayingExchange Answering(MySqlFamilyOpenAnswer answer, params CaptureCall[] calls)
    {
        var capture = new DescribeCapture(SidecarValues.Engine.MySql);
        capture.Add(
            new CaptureCall(
                MySqlFamilyCallNames.Open,
                CaptureJson.ToElement(MySqlFamilyOpenRequest.Instance),
                CaptureJson.ToElement(answer)
            )
        );
        foreach (var call in calls)
        {
            capture.Add(call);
        }

        return new ReplayingExchange(capture);
    }

    // A recorded "prepare" of the request, answered as the test gives.
    public static CaptureCall Prepared(MySqlFamilyPrepareRequest request, MySqlFamilyPrepareAnswer answer) =>
        new(MySqlFamilyCallNames.Prepare, CaptureJson.ToElement(request), CaptureJson.ToElement(answer));
}
