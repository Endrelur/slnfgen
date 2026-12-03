using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.TestSupport;
using Xunit;
using static SlnfGen.Infrastructure.Tests.Support.EvaluatedReads;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Compares the value functions, the string and path functions and the OSPlatform member with the values that dotnet msbuild gives
/// (accuracy-gaps T3, scenarios 34, 35, 36 and 87). The table was produced once, with SDK 11.0.100 on Linux, by this command:
/// env -i HOME=$HOME PATH=$PATH DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 LANG=C.UTF-8 python3 probe_gen.py
/// (probe_gen.py writes the probe project and reads its properties with dotnet msbuild -getProperty; the scratch script is not part of
/// the repository). The operating-system values are in OperatingSystemTableTests. The monikers outside the table are not here:
/// the spec makes them Unknown, while MSBuild gives False or Unsupported.
/// </summary>
public sealed class MSBuildValueTableTests : IDisposable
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

        ProjectReferences references = Read(solution, Project);

        Edges(references).Order(StringComparer.Ordinal).ToList().ShouldBe(Expected().Order(StringComparer.Ordinal).ToList());
        references.Unresolved.ShouldBeEmpty();
    }

    [Fact]
    public void CaseFunctions_GiveTheCaseOfMSBuild_CheckedOrdinally()
    {
        // The table above compares its values without regard to case, so a ToUpper that returned its input would still pass it.
        // Here each include is the value that MSBuild gives, and the edges are compared ordinally.
        // Each input gives a result that differs from the others by more than case: edges are one path each, compared without case.
        solution.WriteText(Project, SdkProject(
            "<PropertyGroup><IN00>a/b/c.txt</IN00><IN01>x/Mixed.Txt</IN01><IN02>p/q.Dat</IN02><IN03>Mixed/Case.Ext</IN03></PropertyGroup>\n"
            + "<ItemGroup>\n"
            + "<ProjectReference Include=\"$(IN00.ToUpperInvariant())\" />\n"
            + "<ProjectReference Include=\"$(IN01.ToLowerInvariant())\" />\n"
            + "<ProjectReference Include=\"$(IN02.ToUpper())\" />\n"
            + "<ProjectReference Include=\"$(IN03.ToLower())\" />\n"
            + "</ItemGroup>"));
        List<string> expected = ["A/A/B/C.TXT", "A/P/Q.DAT", "A/mixed/case.ext", "A/x/mixed.txt"];

        ProjectReferences references = Read(solution, Project);

        Edges(references).Order(StringComparer.Ordinal).ToList().ShouldBe(expected);
    }

    [Fact]
    public void EndsWith_IsCaseSensitive_LikeMSBuild()
    {
        // MSBuild's EndsWith is ordinal: 'a/b/c.txt' does not end with '.TXT'. The condition compares the printed result.
        solution.WriteText(Project, SdkProject(
            "<PropertyGroup><IN00>a/b/c.txt</IN00><Upper>$(IN00.EndsWith('.TXT'))</Upper><Lower>$(IN00.EndsWith('.txt'))</Lower></PropertyGroup>\n"
            + "<ItemGroup>\n"
            + "<ProjectReference Include=\"Gone.csproj\" Condition=\"'$(Upper)' == 'True'\" />\n"
            + "<ProjectReference Include=\"Kept.csproj\" Condition=\"'$(Lower)' == 'True'\" />\n"
            + "</ItemGroup>"));

        ProjectReferences references = Read(solution, Project);

        Edges(references).ShouldBe(["A/Kept.csproj"]);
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
        ("IN00", "a/b/c.txt"),
        ("IN01", "c.txt"),
        ("IN02", "/"),
        ("IN03", "/a"),
        ("IN04", "a/"),
        ("IN05", ""),
        ("IN06", "  pad  "),
        ("IN07", "xx/apphost"),
        ("IN08", "AbC"),
        ("IN09", "/usr/local/x/"),
        ("IN10", "a//b"),
        ("IN11", "apphost"),
        ("IN12", "ab  "),
    ];

    /// <summary>The expressions, with the values that dotnet msbuild gave.</summary>
    private static readonly (string Expression, string Value)[] Cases =
    [
        ("$([System.Runtime.InteropServices.OSPlatform]::Windows)", "WINDOWS"),
        ("$([System.Runtime.InteropServices.OSPlatform]::Linux)", "LINUX"),
        ("$([System.Runtime.InteropServices.OSPlatform]::OSX)", "OSX"),
        ("$([System.Runtime.InteropServices.OSPlatform]::FreeBSD)", "FREEBSD"),
        ("$([MSBuild]::GetTargetPlatformIdentifier('net472'))", ""),
        ("$([MSBuild]::GetTargetFrameworkIdentifier('net472'))", ".NETFramework"),
        ("$([MSBuild]::GetTargetFrameworkVersion('net472'))", "4.7.2"),
        ("$([MSBuild]::GetTargetPlatformIdentifier('net48'))", ""),
        ("$([MSBuild]::GetTargetFrameworkIdentifier('net48'))", ".NETFramework"),
        ("$([MSBuild]::GetTargetFrameworkVersion('net48'))", "4.8"),
        ("$([MSBuild]::GetTargetPlatformIdentifier('netstandard2.0'))", ""),
        ("$([MSBuild]::GetTargetFrameworkIdentifier('netstandard2.0'))", ".NETStandard"),
        ("$([MSBuild]::GetTargetFrameworkVersion('netstandard2.0'))", "2.0"),
        ("$([MSBuild]::GetTargetPlatformIdentifier('netstandard2.1'))", ""),
        ("$([MSBuild]::GetTargetFrameworkIdentifier('netstandard2.1'))", ".NETStandard"),
        ("$([MSBuild]::GetTargetFrameworkVersion('netstandard2.1'))", "2.1"),
        ("$([MSBuild]::GetTargetPlatformIdentifier('netcoreapp3.1'))", ""),
        ("$([MSBuild]::GetTargetFrameworkIdentifier('netcoreapp3.1'))", ".NETCoreApp"),
        ("$([MSBuild]::GetTargetFrameworkVersion('netcoreapp3.1'))", "3.1"),
        ("$([MSBuild]::GetTargetPlatformIdentifier('net5.0'))", ""),
        ("$([MSBuild]::GetTargetFrameworkIdentifier('net5.0'))", ".NETCoreApp"),
        ("$([MSBuild]::GetTargetFrameworkVersion('net5.0'))", "5.0"),
        ("$([MSBuild]::GetTargetPlatformIdentifier('net6.0'))", ""),
        ("$([MSBuild]::GetTargetFrameworkIdentifier('net6.0'))", ".NETCoreApp"),
        ("$([MSBuild]::GetTargetFrameworkVersion('net6.0'))", "6.0"),
        ("$([MSBuild]::GetTargetPlatformIdentifier('net8.0'))", ""),
        ("$([MSBuild]::GetTargetFrameworkIdentifier('net8.0'))", ".NETCoreApp"),
        ("$([MSBuild]::GetTargetFrameworkVersion('net8.0'))", "8.0"),
        ("$([MSBuild]::GetTargetPlatformIdentifier('net10.0'))", ""),
        ("$([MSBuild]::GetTargetFrameworkIdentifier('net10.0'))", ".NETCoreApp"),
        ("$([MSBuild]::GetTargetFrameworkVersion('net10.0'))", "10.0"),
        ("$([MSBuild]::GetTargetPlatformIdentifier('net8.0-windows'))", "windows"),
        ("$([MSBuild]::GetTargetFrameworkIdentifier('net8.0-windows'))", ".NETCoreApp"),
        ("$([MSBuild]::GetTargetFrameworkVersion('net8.0-windows'))", "8.0"),
        ("$([MSBuild]::GetTargetPlatformIdentifier('net8.0-ios17.0'))", "ios"),
        ("$([MSBuild]::GetTargetFrameworkIdentifier('net8.0-ios17.0'))", ".NETCoreApp"),
        ("$([MSBuild]::GetTargetFrameworkVersion('net8.0-ios17.0'))", "8.0"),
        ("$([MSBuild]::GetTargetPlatformIdentifier('net6.0-android'))", "android"),
        ("$([MSBuild]::GetTargetFrameworkIdentifier('net6.0-android'))", ".NETCoreApp"),
        ("$([MSBuild]::GetTargetFrameworkVersion('net6.0-android'))", "6.0"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net472', 'net472'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net472', 'net48'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net472', 'netstandard2.0'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net472', 'netstandard2.1'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net472', 'netcoreapp3.1'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net472', 'net5.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net472', 'net6.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net472', 'net8.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net472', 'net10.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net472', 'net8.0-windows'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net472', 'net8.0-ios17.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net472', 'net6.0-android'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net48', 'net472'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net48', 'net48'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net48', 'netstandard2.0'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net48', 'netstandard2.1'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net48', 'netcoreapp3.1'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net48', 'net5.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net48', 'net6.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net48', 'net8.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net48', 'net10.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net48', 'net8.0-windows'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net48', 'net8.0-ios17.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net48', 'net6.0-android'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netstandard2.0', 'net472'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netstandard2.0', 'net48'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netstandard2.0', 'netstandard2.0'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netstandard2.0', 'netstandard2.1'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netstandard2.0', 'netcoreapp3.1'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netstandard2.0', 'net5.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netstandard2.0', 'net6.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netstandard2.0', 'net8.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netstandard2.0', 'net10.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netstandard2.0', 'net8.0-windows'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netstandard2.0', 'net8.0-ios17.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netstandard2.0', 'net6.0-android'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netstandard2.1', 'net472'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netstandard2.1', 'net48'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netstandard2.1', 'netstandard2.0'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netstandard2.1', 'netstandard2.1'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netstandard2.1', 'netcoreapp3.1'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netstandard2.1', 'net5.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netstandard2.1', 'net6.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netstandard2.1', 'net8.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netstandard2.1', 'net10.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netstandard2.1', 'net8.0-windows'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netstandard2.1', 'net8.0-ios17.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netstandard2.1', 'net6.0-android'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netcoreapp3.1', 'net472'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netcoreapp3.1', 'net48'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netcoreapp3.1', 'netstandard2.0'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netcoreapp3.1', 'netstandard2.1'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netcoreapp3.1', 'netcoreapp3.1'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netcoreapp3.1', 'net5.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netcoreapp3.1', 'net6.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netcoreapp3.1', 'net8.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netcoreapp3.1', 'net10.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netcoreapp3.1', 'net8.0-windows'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netcoreapp3.1', 'net8.0-ios17.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('netcoreapp3.1', 'net6.0-android'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net5.0', 'net472'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net5.0', 'net48'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net5.0', 'netstandard2.0'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net5.0', 'netstandard2.1'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net5.0', 'netcoreapp3.1'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net5.0', 'net5.0'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net5.0', 'net6.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net5.0', 'net8.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net5.0', 'net10.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net5.0', 'net8.0-windows'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net5.0', 'net8.0-ios17.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net5.0', 'net6.0-android'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net6.0', 'net472'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net6.0', 'net48'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net6.0', 'netstandard2.0'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net6.0', 'netstandard2.1'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net6.0', 'netcoreapp3.1'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net6.0', 'net5.0'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net6.0', 'net6.0'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net6.0', 'net8.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net6.0', 'net10.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net6.0', 'net8.0-windows'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net6.0', 'net8.0-ios17.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net6.0', 'net6.0-android'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0', 'net472'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0', 'net48'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0', 'netstandard2.0'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0', 'netstandard2.1'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0', 'netcoreapp3.1'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0', 'net5.0'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0', 'net6.0'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0', 'net8.0'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0', 'net10.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0', 'net8.0-windows'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0', 'net8.0-ios17.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0', 'net6.0-android'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net10.0', 'net472'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net10.0', 'net48'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net10.0', 'netstandard2.0'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net10.0', 'netstandard2.1'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net10.0', 'netcoreapp3.1'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net10.0', 'net5.0'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net10.0', 'net6.0'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net10.0', 'net8.0'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net10.0', 'net10.0'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net10.0', 'net8.0-windows'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net10.0', 'net8.0-ios17.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net10.0', 'net6.0-android'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0-windows', 'net472'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0-windows', 'net48'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0-windows', 'netstandard2.0'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0-windows', 'netstandard2.1'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0-windows', 'netcoreapp3.1'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0-windows', 'net5.0'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0-windows', 'net6.0'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0-windows', 'net8.0'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0-windows', 'net10.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0-windows', 'net8.0-windows'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0-windows', 'net8.0-ios17.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0-windows', 'net6.0-android'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0-ios17.0', 'net472'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0-ios17.0', 'net48'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0-ios17.0', 'netstandard2.0'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0-ios17.0', 'netstandard2.1'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0-ios17.0', 'netcoreapp3.1'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0-ios17.0', 'net5.0'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0-ios17.0', 'net6.0'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0-ios17.0', 'net8.0'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0-ios17.0', 'net10.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0-ios17.0', 'net8.0-windows'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0-ios17.0', 'net8.0-ios17.0'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net8.0-ios17.0', 'net6.0-android'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net6.0-android', 'net472'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net6.0-android', 'net48'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net6.0-android', 'netstandard2.0'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net6.0-android', 'netstandard2.1'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net6.0-android', 'netcoreapp3.1'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net6.0-android', 'net5.0'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net6.0-android', 'net6.0'))", "True"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net6.0-android', 'net8.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net6.0-android', 'net10.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net6.0-android', 'net8.0-windows'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net6.0-android', 'net8.0-ios17.0'))", "False"),
        ("$([MSBuild]::IsTargetFrameworkCompatible('net6.0-android', 'net6.0-android'))", "True"),
        ("$(IN00.TrimEnd())", "a/b/c.txt"),
        ("$(IN00.TrimEnd('/'))", "a/b/c.txt"),
        ("$(IN00.TrimStart('/'))", "a/b/c.txt"),
        ("$(IN00.Trim())", "a/b/c.txt"),
        ("$(IN00.Trim('/'))", "a/b/c.txt"),
        ("$(IN00.ToLowerInvariant())", "a/b/c.txt"),
        ("$(IN00.ToUpperInvariant())", "A/B/C.TXT"),
        ("$(IN00.ToLower())", "a/b/c.txt"),
        ("$(IN00.ToUpper())", "A/B/C.TXT"),
        ("$(IN00.EndsWith('apphost'))", "False"),
        ("$(IN00.ToLowerInvariant().EndsWith('apphost'))", "False"),
        ("$(IN00.TrimEnd('/').ToUpperInvariant())", "A/B/C.TXT"),
        ("$([System.IO.Path]::GetDirectoryName('$(IN00)'))", "a/b"),
        ("$([System.String]::Copy('$(IN00)'))", "a/b/c.txt"),
        ("$(IN01.TrimEnd())", "c.txt"),
        ("$(IN01.TrimEnd('/'))", "c.txt"),
        ("$(IN01.TrimStart('/'))", "c.txt"),
        ("$(IN01.Trim())", "c.txt"),
        ("$(IN01.Trim('/'))", "c.txt"),
        ("$(IN01.ToLowerInvariant())", "c.txt"),
        ("$(IN01.ToUpperInvariant())", "C.TXT"),
        ("$(IN01.ToLower())", "c.txt"),
        ("$(IN01.ToUpper())", "C.TXT"),
        ("$(IN01.EndsWith('apphost'))", "False"),
        ("$(IN01.ToLowerInvariant().EndsWith('apphost'))", "False"),
        ("$(IN01.TrimEnd('/').ToUpperInvariant())", "C.TXT"),
        ("$([System.IO.Path]::GetDirectoryName('$(IN01)'))", ""),
        ("$([System.String]::Copy('$(IN01)'))", "c.txt"),
        ("$(IN02.TrimEnd())", "/"),
        ("$(IN02.TrimEnd('/'))", ""),
        ("$(IN02.TrimStart('/'))", ""),
        ("$(IN02.Trim())", "/"),
        ("$(IN02.Trim('/'))", ""),
        ("$(IN02.ToLowerInvariant())", "/"),
        ("$(IN02.ToUpperInvariant())", "/"),
        ("$(IN02.ToLower())", "/"),
        ("$(IN02.ToUpper())", "/"),
        ("$(IN02.EndsWith('apphost'))", "False"),
        ("$(IN02.ToLowerInvariant().EndsWith('apphost'))", "False"),
        ("$(IN02.TrimEnd('/').ToUpperInvariant())", ""),
        ("$([System.IO.Path]::GetDirectoryName('$(IN02)'))", ""),
        ("$([System.String]::Copy('$(IN02)'))", "/"),
        ("$(IN03.TrimEnd())", "/a"),
        ("$(IN03.TrimEnd('/'))", "/a"),
        ("$(IN03.TrimStart('/'))", "a"),
        ("$(IN03.Trim())", "/a"),
        ("$(IN03.Trim('/'))", "a"),
        ("$(IN03.ToLowerInvariant())", "/a"),
        ("$(IN03.ToUpperInvariant())", "/A"),
        ("$(IN03.ToLower())", "/a"),
        ("$(IN03.ToUpper())", "/A"),
        ("$(IN03.EndsWith('apphost'))", "False"),
        ("$(IN03.ToLowerInvariant().EndsWith('apphost'))", "False"),
        ("$(IN03.TrimEnd('/').ToUpperInvariant())", "/A"),
        ("$([System.IO.Path]::GetDirectoryName('$(IN03)'))", "/"),
        ("$([System.String]::Copy('$(IN03)'))", "/a"),
        ("$(IN04.TrimEnd())", "a/"),
        ("$(IN04.TrimEnd('/'))", "a"),
        ("$(IN04.TrimStart('/'))", "a/"),
        ("$(IN04.Trim())", "a/"),
        ("$(IN04.Trim('/'))", "a"),
        ("$(IN04.ToLowerInvariant())", "a/"),
        ("$(IN04.ToUpperInvariant())", "A/"),
        ("$(IN04.ToLower())", "a/"),
        ("$(IN04.ToUpper())", "A/"),
        ("$(IN04.EndsWith('apphost'))", "False"),
        ("$(IN04.ToLowerInvariant().EndsWith('apphost'))", "False"),
        ("$(IN04.TrimEnd('/').ToUpperInvariant())", "A"),
        ("$([System.IO.Path]::GetDirectoryName('$(IN04)'))", "a"),
        ("$([System.String]::Copy('$(IN04)'))", "a/"),
        ("$(IN05.TrimEnd())", ""),
        ("$(IN05.TrimEnd('/'))", ""),
        ("$(IN05.TrimStart('/'))", ""),
        ("$(IN05.Trim())", ""),
        ("$(IN05.Trim('/'))", ""),
        ("$(IN05.ToLowerInvariant())", ""),
        ("$(IN05.ToUpperInvariant())", ""),
        ("$(IN05.ToLower())", ""),
        ("$(IN05.ToUpper())", ""),
        ("$(IN05.EndsWith('apphost'))", "False"),
        ("$(IN05.ToLowerInvariant().EndsWith('apphost'))", "False"),
        ("$(IN05.TrimEnd('/').ToUpperInvariant())", ""),
        ("$([System.IO.Path]::GetDirectoryName('$(IN05)'))", ""),
        ("$([System.String]::Copy('$(IN05)'))", ""),
        ("$(IN07.TrimEnd())", "xx/apphost"),
        ("$(IN07.TrimEnd('/'))", "xx/apphost"),
        ("$(IN07.TrimStart('/'))", "xx/apphost"),
        ("$(IN07.Trim())", "xx/apphost"),
        ("$(IN07.Trim('/'))", "xx/apphost"),
        ("$(IN07.ToLowerInvariant())", "xx/apphost"),
        ("$(IN07.ToUpperInvariant())", "XX/APPHOST"),
        ("$(IN07.ToLower())", "xx/apphost"),
        ("$(IN07.ToUpper())", "XX/APPHOST"),
        ("$(IN07.EndsWith('apphost'))", "True"),
        ("$(IN07.ToLowerInvariant().EndsWith('apphost'))", "True"),
        ("$(IN07.TrimEnd('/').ToUpperInvariant())", "XX/APPHOST"),
        ("$([System.IO.Path]::GetDirectoryName('$(IN07)'))", "xx"),
        ("$([System.String]::Copy('$(IN07)'))", "xx/apphost"),
        ("$(IN08.TrimEnd())", "AbC"),
        ("$(IN08.TrimEnd('/'))", "AbC"),
        ("$(IN08.TrimStart('/'))", "AbC"),
        ("$(IN08.Trim())", "AbC"),
        ("$(IN08.Trim('/'))", "AbC"),
        ("$(IN08.ToLowerInvariant())", "abc"),
        ("$(IN08.ToUpperInvariant())", "ABC"),
        ("$(IN08.ToLower())", "abc"),
        ("$(IN08.ToUpper())", "ABC"),
        ("$(IN08.EndsWith('apphost'))", "False"),
        ("$(IN08.ToLowerInvariant().EndsWith('apphost'))", "False"),
        ("$(IN08.TrimEnd('/').ToUpperInvariant())", "ABC"),
        ("$([System.IO.Path]::GetDirectoryName('$(IN08)'))", ""),
        ("$([System.String]::Copy('$(IN08)'))", "AbC"),
        ("$(IN09.TrimEnd())", "/usr/local/x/"),
        ("$(IN09.TrimEnd('/'))", "/usr/local/x"),
        ("$(IN09.TrimStart('/'))", "usr/local/x/"),
        ("$(IN09.Trim())", "/usr/local/x/"),
        ("$(IN09.Trim('/'))", "usr/local/x"),
        ("$(IN09.ToLowerInvariant())", "/usr/local/x/"),
        ("$(IN09.ToUpperInvariant())", "/USR/LOCAL/X/"),
        ("$(IN09.ToLower())", "/usr/local/x/"),
        ("$(IN09.ToUpper())", "/USR/LOCAL/X/"),
        ("$(IN09.EndsWith('apphost'))", "False"),
        ("$(IN09.ToLowerInvariant().EndsWith('apphost'))", "False"),
        ("$(IN09.TrimEnd('/').ToUpperInvariant())", "/USR/LOCAL/X"),
        ("$([System.IO.Path]::GetDirectoryName('$(IN09)'))", "/usr/local/x"),
        ("$([System.String]::Copy('$(IN09)'))", "/usr/local/x/"),
        ("$(IN10.TrimEnd())", "a//b"),
        ("$(IN10.TrimEnd('/'))", "a//b"),
        ("$(IN10.TrimStart('/'))", "a//b"),
        ("$(IN10.Trim())", "a//b"),
        ("$(IN10.Trim('/'))", "a//b"),
        ("$(IN10.ToLowerInvariant())", "a//b"),
        ("$(IN10.ToUpperInvariant())", "A//B"),
        ("$(IN10.ToLower())", "a//b"),
        ("$(IN10.ToUpper())", "A//B"),
        ("$(IN10.EndsWith('apphost'))", "False"),
        ("$(IN10.ToLowerInvariant().EndsWith('apphost'))", "False"),
        ("$(IN10.TrimEnd('/').ToUpperInvariant())", "A//B"),
        ("$([System.IO.Path]::GetDirectoryName('$(IN10)'))", "a"),
        ("$([System.String]::Copy('$(IN10)'))", "a//b"),
        ("$(IN11.TrimEnd())", "apphost"),
        ("$(IN11.TrimEnd('/'))", "apphost"),
        ("$(IN11.TrimStart('/'))", "apphost"),
        ("$(IN11.Trim())", "apphost"),
        ("$(IN11.Trim('/'))", "apphost"),
        ("$(IN11.ToLowerInvariant())", "apphost"),
        ("$(IN11.ToUpperInvariant())", "APPHOST"),
        ("$(IN11.ToLower())", "apphost"),
        ("$(IN11.ToUpper())", "APPHOST"),
        ("$(IN11.EndsWith('apphost'))", "True"),
        ("$(IN11.ToLowerInvariant().EndsWith('apphost'))", "True"),
        ("$(IN11.TrimEnd('/').ToUpperInvariant())", "APPHOST"),
        ("$([System.IO.Path]::GetDirectoryName('$(IN11)'))", ""),
        ("$([System.String]::Copy('$(IN11)'))", "apphost"),
    ];
}
