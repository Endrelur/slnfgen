using Shouldly;
using System.Reflection;
using Xunit;

namespace SlnfGen.Infrastructure.Tests;

/// <summary>
/// Checks that the Infrastructure assembly is built and loadable by the test host.
/// </summary>
public sealed class InfrastructureAssemblyTests
{
    [Fact]
    public void InfrastructureAssemblyIsLoadableUnderItsName()
    {
        var infrastructureAssembly = Assembly.Load("SlnfGen.Infrastructure");

        infrastructureAssembly.GetName().Name.ShouldBe("SlnfGen.Infrastructure");
    }
}
