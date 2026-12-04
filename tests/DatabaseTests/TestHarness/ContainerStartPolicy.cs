namespace SqlSource.DatabaseTests.TestHarness;

// How EngineImage.StartAsync starts a container of an engine: once, or through SqlServerStart, which starts it again
// after sqlservr's crash at its start (TD-0072).  An enum and not an interface, since there are two; a third member
// fails StartAsync until it has its arm.
internal enum ContainerStartPolicy
{
    Once,
    AgainAfterSqlServerCrash,
}
