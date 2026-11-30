using Shouldly;
using System.Reflection;
using Xunit;

namespace SlnfGen.Domain.Tests;

/// <summary>
/// Checks that the Domain assembly is built and loadable by the test host.
/// </summary>
public sealed class DomainAssemblyTests
{
    [Fact]
    public void DomainAssemblyIsLoadableUnderItsName()
    {
        var domainAssembly = Assembly.Load("SlnfGen.Domain");

        domainAssembly.GetName().Name.ShouldBe("SlnfGen.Domain");
    }
}
