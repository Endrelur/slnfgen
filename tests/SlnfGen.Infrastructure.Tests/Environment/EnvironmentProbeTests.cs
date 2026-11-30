using Shouldly;
using SlnfGen.Infrastructure.Environment;
using SlnfGen.Infrastructure.FileSystem;
using SlnfGen.Infrastructure.Tests.Support;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Environment;

/// <summary>
/// Checks the environment probe against fake host facts and variables and real files, so that the SDK search is
/// verified without the SDK installed.
/// </summary>
public sealed class EnvironmentProbeTests : IDisposable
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
    public void RuntimeDescription_ReturnsTheHostDescription()
    {
        EnvironmentProbe probe = ProbeWith(host: new FakeHostFacts(runtimeDescription: ".NET 10.0.0"));

        probe.RuntimeDescription.ShouldBe(".NET 10.0.0");
    }

    [Fact]
    public void IsDotnetSdkAvailable_DotnetOnPath_ReturnsTrue()
    {
        string binDirectory = directory.PathOf("bin");
        Directory.CreateDirectory(binDirectory);
        File.WriteAllText(Path.Combine(binDirectory, "dotnet"), string.Empty);
        EnvironmentProbe probe = ProbeWith(variables: new FakeEnvironmentVariables(("PATH", binDirectory)));

        probe.IsDotnetSdkAvailable().ShouldBeTrue();
    }

    [Fact]
    public void IsDotnetSdkAvailable_DotnetExeOnPath_ReturnsTrue()
    {
        string binDirectory = directory.PathOf("bin");
        Directory.CreateDirectory(binDirectory);
        File.WriteAllText(Path.Combine(binDirectory, "dotnet.exe"), string.Empty);
        EnvironmentProbe probe = ProbeWith(variables: new FakeEnvironmentVariables(("PATH", binDirectory)));

        probe.IsDotnetSdkAvailable().ShouldBeTrue();
    }

    [Fact]
    public void IsDotnetSdkAvailable_OnlyPathEntryIsAnotherFolder_ReturnsFalse()
    {
        string emptyDirectory = directory.PathOf("empty");
        Directory.CreateDirectory(emptyDirectory);
        EnvironmentProbe probe = ProbeWith(variables: new FakeEnvironmentVariables(("PATH", emptyDirectory)));

        probe.IsDotnetSdkAvailable().ShouldBeFalse();
    }

    [Fact]
    public void IsDotnetSdkAvailable_DotnetRootHoldsTheExecutable_ReturnsTrue()
    {
        string dotnetRoot = directory.PathOf("dotnet-root");
        Directory.CreateDirectory(dotnetRoot);
        File.WriteAllText(Path.Combine(dotnetRoot, "dotnet"), string.Empty);
        EnvironmentProbe probe = ProbeWith(variables: new FakeEnvironmentVariables(("DOTNET_ROOT", dotnetRoot)));

        probe.IsDotnetSdkAvailable().ShouldBeTrue();
    }

    [Fact]
    public void IsDotnetSdkAvailable_NoPathAndNoDotnetRoot_ReturnsFalse()
    {
        EnvironmentProbe probe = ProbeWith(variables: new FakeEnvironmentVariables());

        probe.IsDotnetSdkAvailable().ShouldBeFalse();
    }

    [Fact]
    public void IsDotnetSdkAvailable_DoesNotStartTheExecutable()
    {
        if (!OperatingSystem.IsLinux())
        {
            Assert.Skip("The marker script needs a Linux executable bit.");
            return;
        }

        string binDirectory = directory.PathOf("bin");
        string marker = directory.PathOf("started.marker");
        Directory.CreateDirectory(binDirectory);
        string script = Path.Combine(binDirectory, "dotnet");
        File.WriteAllText(script, $"#!/bin/sh\ntouch '{marker}'\n");
        File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        EnvironmentProbe probe = ProbeWith(variables: new FakeEnvironmentVariables(("PATH", binDirectory)));

        probe.IsDotnetSdkAvailable().ShouldBeTrue();

        File.Exists(marker).ShouldBeFalse();
    }

    [Fact]
    public void IsInteractiveTerminal_OutputRedirected_ReturnsFalse()
    {
        EnvironmentProbe probe = ProbeWith(host: new FakeHostFacts(isOutputRedirected: true));

        probe.IsInteractiveTerminal.ShouldBeFalse();
    }

    [Fact]
    public void IsInteractiveTerminal_CiVariableSet_ReturnsFalse()
    {
        EnvironmentProbe probe = ProbeWith(
            host: new FakeHostFacts(isOutputRedirected: false),
            variables: new FakeEnvironmentVariables(("CI", "true")));

        probe.IsInteractiveTerminal.ShouldBeFalse();
    }

    [Fact]
    public void IsInteractiveTerminal_TerminalWithoutCi_ReturnsTrue()
    {
        EnvironmentProbe probe = ProbeWith(host: new FakeHostFacts(isOutputRedirected: false));

        probe.IsInteractiveTerminal.ShouldBeTrue();
    }

    [Fact]
    public void IsInteractiveTerminal_CiVariableEmpty_CountsAsNotSet()
    {
        EnvironmentProbe probe = ProbeWith(
            host: new FakeHostFacts(isOutputRedirected: false),
            variables: new FakeEnvironmentVariables(("CI", string.Empty)));

        probe.IsInteractiveTerminal.ShouldBeTrue();
    }

    private static EnvironmentProbe ProbeWith(FakeHostFacts? host = null, FakeEnvironmentVariables? variables = null)
    {
        return new EnvironmentProbe(
            host ?? new FakeHostFacts(),
            variables ?? new FakeEnvironmentVariables(),
            new FileSystemProbe());
    }
}
