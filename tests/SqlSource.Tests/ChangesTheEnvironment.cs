using Xunit;

namespace SqlSource.Tests;

// The collection of the tests that change the environment of the test process, which every test class shares.  Its
// tests run while no other test does; each puts back what it changed.
[CollectionDefinition(nameof(ChangesTheEnvironment), DisableParallelization = true)]
public sealed class ChangesTheEnvironment;
