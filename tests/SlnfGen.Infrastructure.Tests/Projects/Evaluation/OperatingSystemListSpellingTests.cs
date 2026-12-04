using Shouldly;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Infrastructure.Projects.Evaluation;
using Xunit;
using static SlnfGen.Infrastructure.Tests.Support.EvaluatedReads;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks the spelling of a configured operating system list: a name that repeats in another case is listed once, with the
/// spelling of its first occurrence, and the internal key keeps the reserved name that the configuration check refuses.
/// </summary>
public sealed class OperatingSystemListSpellingTests
{
    [Fact]
    public void SystemsOf_ANameThatRepeatsInAnotherCase_IsListedOnce()
    {
        List<string> systems = [.. DimensionValues.SystemsOf(Properties((SlnfGenConfig.OperatingSystemsProperty, "Linux;linux")))];

        systems.ShouldBe(["Linux"]);
    }

    [Fact]
    public void SystemsOf_RepeatedNamesWithSpacesAndMixedCase_KeepTheFirstSpellingInOrder()
    {
        List<string> systems = [.. DimensionValues.SystemsOf(Properties((SlnfGenConfig.OperatingSystemsProperty, "windows; Windows ;WINDOWS;linux;Linux")))];

        systems.ShouldBe(["windows", "linux"]);
    }

    [Fact]
    public void OperatingSystemsProperty_IsTheColonNamedInternalKey()
    {
        // The key is pinned by its literal value: the configuration check refuses the colon form, so the internal key keeps it.
        SlnfGenConfig.OperatingSystemsProperty.ShouldBe("SlnfGen:OperatingSystems");
    }
}
