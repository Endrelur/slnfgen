using Shouldly;
using System.Reflection;
using Xunit;

namespace SlnfGen.Application.Tests;

/// <summary>
/// Checks that the Application assembly is built and loadable by the test host.
/// </summary>
public sealed class ApplicationAssemblyTests
{
    [Fact]
    public void ApplicationAssemblyIsLoadableUnderItsName()
    {
        var applicationAssembly = Assembly.Load("SlnfGen.Application");

        applicationAssembly.GetName().Name.ShouldBe("SlnfGen.Application");
    }
}
