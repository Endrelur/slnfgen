using Shouldly;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Contracts.Projects;
using SlnfGen.Infrastructure.Projects.Evaluation;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;
using static SlnfGen.Infrastructure.Tests.Support.EvaluatedReads;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Compares the operating-system values with the values that dotnet msbuild gives on Linux, with the operating system fixed to linux
/// (accuracy-gaps T3, scenarios 22, 23 and 87). The table was produced once, with SDK 11.0.100 on Linux, by this command:
/// env -i HOME=$HOME PATH=$PATH DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 LANG=C.UTF-8 python3 probe_gen.py
/// (probe_gen.py writes the probe project and reads its properties with dotnet msbuild -getProperty; the scratch script is not part of
/// the repository). The operating-system values are in OperatingSystemTableTests. The monikers outside the table are not here:
/// the spec makes them Unknown, while MSBuild gives False or Unsupported.
/// </summary>
public sealed class OperatingSystemTableTests : IDisposable
{
    private const string Project = "A/A.csproj";

    private readonly TempDirectory solution = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
    }

    [Fact]
    public void ValueFunctionsAndStringFunctions_GiveTheValuesOfMSBuild()
    {
        // Each case is a property R0001.., and a ProjectReference whose condition compares it with the value that MSBuild gave.
        // A case the engine gets wrong shows up as a missing edge.
        solution.WriteText(Project, SdkProject(Body()));

        ProjectReferences references = DimensionReads.Read(solution, new EvaluationRun(), Project, Properties((SlnfGenConfig.OperatingSystemsProperty, "linux")));

        Edges(references).Order(StringComparer.Ordinal).ToList().ShouldBe(Expected().Order(StringComparer.Ordinal).ToList());
        references.Unresolved.ShouldBeEmpty();
    }

    private static string Body()
    {
        List<string> lines = ["<PropertyGroup>"];
        foreach ((string name, string value) in Inputs)
        {
            lines.Add($"<{name}>{value}</{name}>");
        }

        for (int index = 0; index < Cases.Length; index++)
        {
            lines.Add($"<R{index:D4}>{Cases[index].Expression}</R{index:D4}>");
        }

        lines.Add("</PropertyGroup>");
        lines.Add("<ItemGroup>");
        for (int index = 0; index < Cases.Length; index++)
        {
            lines.Add($"<ProjectReference Include=\"P{index:D4}.csproj\" Condition=\"'$(R{index:D4})' == '{Cases[index].Value}'\" />");
        }

        lines.Add("</ItemGroup>");
        return string.Join('\n', lines);
    }

    private static List<string> Expected()
    {
        return [.. Enumerable.Range(0, Cases.Length).Select(index => $"A/P{index:D4}.csproj")];
    }

    /// <summary>The inputs, as the properties IN00.. of the probe project.</summary>
    private static readonly (string Name, string Value)[] Inputs =
    [

    ];

    /// <summary>The expressions, with the values that dotnet msbuild gave.</summary>
    private static readonly (string Expression, string Value)[] Cases =
    [
        ("$(OS)", "Unix"),
        ("$([MSBuild]::IsOSUnixLike())", "True"),
        ("$([MSBuild]::IsOSPlatform('Windows'))", "False"),
        ("$([MSBuild]::IsOSPlatform('Linux'))", "True"),
        ("$([MSBuild]::IsOSPlatform('OSX'))", "False"),
        ("$([MSBuild]::IsOSPlatform('FreeBSD'))", "False"),
        ("$([MSBuild]::IsOSPlatform('Plan9'))", "False"),
        ("$([MSBuild]::IsOSPlatform('linux'))", "True"),
        ("$([System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform($([System.Runtime.InteropServices.OSPlatform]::Windows)))", "False"),
        ("$([System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform($([System.Runtime.InteropServices.OSPlatform]::Linux)))", "True"),
        ("$([System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform($([System.Runtime.InteropServices.OSPlatform]::OSX)))", "False"),
        ("$([System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform($([System.Runtime.InteropServices.OSPlatform]::FreeBSD)))", "False"),
        ("$([System.OperatingSystem]::IsWindows())", "False"),
        ("$([System.OperatingSystem]::IsLinux())", "True"),
        ("$([System.OperatingSystem]::IsMacOS())", "False"),
        ("$([System.OperatingSystem]::IsFreeBSD())", "False"),
    ];
}
