using SlnfGen.Contracts.Configuration;
using SlnfGen.Infrastructure.Configuration;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Configuration;

/// <summary>
/// Checks that a configuration the writer produces loads back to an equal configuration.
/// </summary>
public sealed class JsonConfigRoundTripTests : IDisposable
{
    private readonly TempDirectory directory = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        directory.Dispose();
    }

    [Fact]
    public void Write_ThenLoad_ReturnsTheSameConfiguration()
    {
        SlnfGenConfig original = ConfigFixtures.Rich(directory.FullPath);
        string configPath = directory.PathOf("slnfgen.json");
        ResultAssertions.ShouldSucceed(new JsonConfigWriter().Write(configPath, original, includeSchemaReference: true));

        SlnfGenConfig loaded = ResultAssertions.ValueOf(new JsonConfigLoader().Load(configPath));

        ConfigAssertions.ShouldBeSameConfig(loaded, original);
    }
}
