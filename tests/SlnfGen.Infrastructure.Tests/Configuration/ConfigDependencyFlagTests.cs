using Shouldly;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Infrastructure.Configuration;
using SlnfGen.Infrastructure.Tests.Support;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Configuration;

/// <summary>
/// Checks that withDependencies is read for each include and exclude entry on its own, so that an exclude rule that asks
/// for its dependencies keeps that request, whatever the include rule asks for.
/// </summary>
public sealed class ConfigDependencyFlagTests : IDisposable
{
    private readonly TempDirectory directory = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        directory.Dispose();
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void Load_IncludeAndExcludeDependencyFlags_AreMappedIndependently(bool include, bool exclude)
    {
        string includeText = include ? "true" : "false";
        string excludeText = exclude ? "true" : "false";
        string configPath = directory.WriteText(
            "slnfgen.json",
            "{ \"solution\": \"App.sln\", \"filters\": [ { \"name\": \"a\","
                + $" \"include\": [ {{ \"project\": \"A\", \"withDependencies\": {includeText} }} ],"
                + $" \"exclude\": [ {{ \"project\": \"B\", \"withDependencies\": {excludeText} }} ] }} ] }}");

        SlnfGenConfig config = ResultAssertions.ValueOf(new JsonConfigLoader().Load(configPath));

        config.Filters[0].Include.Single().WithDependencies.ShouldBe(include);
        config.Filters[0].Exclude.Single().WithDependencies.ShouldBe(exclude);
    }
}
