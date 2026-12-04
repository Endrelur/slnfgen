namespace SlnfGen.Infrastructure.Tests.Support;

/// <summary>
/// Hand-made repositories whose project reads the target framework, for the comparison of a sliced evaluation with one that
/// keeps every definition: the shapes of the dimension scenarios, with the project at <see cref="SliceChains.Project"/>.
/// </summary>
internal static class DimensionChains
{
    /// <summary>
    /// The property names that the repositories define and read. A run that treats every one of them as relevant cuts nothing.
    /// </summary>
    public static readonly string[] PropertyNames =
    [
        "TargetFramework", "TargetFrameworks", "TargetFrameworkIdentifier", "TargetFrameworkVersion", "LibFrameworks",
        "NetCurrent", "SeenInProps", "UseC", "Configuration", "Configurations", "Platform", "Platforms", "Cfgs", "Plats",
    ];

    /// <summary>
    /// The repositories, by scenario.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, (string Path, string Content)[]> Repositories =
        new Dictionary<string, (string Path, string Content)[]>(StringComparer.Ordinal)
        {
            ["7 frameworks"] =
            [
                (SliceChains.Project, Project("""
                    <PropertyGroup><TargetFrameworks>net8.0;net472;net8.0-android</TargetFrameworks></PropertyGroup>
                    <ItemGroup Condition="'$(TargetFramework)' == 'net472'"><ProjectReference Include="..\Lib1\Lib1.csproj" /></ItemGroup>
                    <ItemGroup Condition="$(TargetFramework.Contains('-android'))"><ProjectReference Include="..\Lib2\Lib2.csproj" /></ItemGroup>
                    <ItemGroup Condition="'$(TargetFrameworkIdentifier)' == '.NETCoreApp'"><ProjectReference Include="..\Lib3\Lib3.csproj" /></ItemGroup>
                    """)),
            ],
            ["8 outer"] =
            [
                (SliceChains.Project, Project("""
                    <PropertyGroup><TargetFrameworks>net8.0;net472</TargetFrameworks></PropertyGroup>
                    <ItemGroup Condition="'$(TargetFramework)' == ''"><ProjectReference Include="..\Lib1\Lib1.csproj" /></ItemGroup>
                    """)),
            ],
            ["13 global"] =
            [
                ("Directory.Build.props", Plain("<PropertyGroup><SeenInProps>$(TargetFramework)</SeenInProps></PropertyGroup>")),
                (SliceChains.Project, Project("""
                    <PropertyGroup>
                      <TargetFrameworks>net8.0;net472</TargetFrameworks>
                      <TargetFramework Condition="'$(TargetFramework)' == 'net472'">net8.0</TargetFramework>
                    </PropertyGroup>
                    <ItemGroup Condition="'$(SeenInProps)' == 'net472'"><ProjectReference Include="..\Lib1\Lib1.csproj" /></ItemGroup>
                    <ItemGroup Condition="'$(TargetFramework)' == 'net472'"><ProjectReference Include="..\Lib2\Lib2.csproj" /></ItemGroup>
                    """)),
            ],
            ["81 list through a property"] =
            [
                ("eng/Versions.props", Plain("<PropertyGroup><LibFrameworks>net8.0;net472</LibFrameworks></PropertyGroup>")),
                ("Directory.Build.props", Plain("""
                    <Import Project="eng/Versions.props" />
                    <PropertyGroup><TargetFrameworks>$(LibFrameworks)</TargetFrameworks></PropertyGroup>
                    """)),
                (SliceChains.Project, Project("""<ItemGroup Condition="'$(TargetFramework)' == 'net472'"><ProjectReference Include="..\Lib1\Lib1.csproj" /></ItemGroup>""")),
            ],
            ["82 undefined entry"] =
            [
                (SliceChains.Project, Project("""
                    <PropertyGroup><TargetFrameworks>$(NetCurrent)-windows;net472</TargetFrameworks></PropertyGroup>
                    <ItemGroup Condition="'$(TargetFramework)' == '$(NetCurrent)-windows'"><ProjectReference Include="..\Lib1\Lib1.csproj" /></ItemGroup>
                    <ItemGroup Condition="'$(TargetFramework)' == 'net472'"><ProjectReference Include="..\Lib2\Lib2.csproj" /></ItemGroup>
                    """)),
            ],
            ["15 configuration"] =
            [
                ("Directory.Build.props", Plain("<PropertyGroup Condition=\"'$(Configuration)' == 'Debug'\"><SeenInProps>true</SeenInProps></PropertyGroup>")),
                (SliceChains.Project, Project("""
                    <ItemGroup Condition="'$(Configuration)' == 'Debug'"><ProjectReference Include="..\Lib1\Lib1.csproj" /></ItemGroup>
                    <ItemGroup Condition="'$(Configuration)' == 'Release'"><ProjectReference Include="..\Lib2\Lib2.csproj" /></ItemGroup>
                    <ItemGroup Condition="'$(SeenInProps)' == 'true'"><ProjectReference Include="..\Lib3\Lib3.csproj" /></ItemGroup>
                    """)),
            ],
            ["16 configurations list"] =
            [
                (SliceChains.Project, Project("""
                    <PropertyGroup><Configurations>Debug;Release;Checked</Configurations></PropertyGroup>
                    <ItemGroup Condition="'$(Configuration)' == 'Checked'"><ProjectReference Include="..\Lib1\Lib1.csproj" /></ItemGroup>
                    """)),
            ],
            ["18 platforms"] =
            [
                (SliceChains.Project, Project("""
                    <PropertyGroup><Platforms>x64;ARM64</Platforms></PropertyGroup>
                    <ItemGroup Condition="'$(Platform)' == 'ARM64'"><ProjectReference Include="..\Lib1\Lib1.csproj" /></ItemGroup>
                    <ItemGroup Condition="'$(Platform)' == 'x64'"><ProjectReference Include="..\Lib2\Lib2.csproj" /></ItemGroup>
                    """)),
            ],
            ["81 configurations and platforms through a property"] =
            [
                ("eng/Versions.props", Plain("<PropertyGroup><Cfgs>Debug;Checked</Cfgs><Plats>x64;ARM64</Plats></PropertyGroup>")),
                ("Directory.Build.props", Plain("""
                    <Import Project="eng/Versions.props" />
                    <PropertyGroup><Configurations>$(Cfgs)</Configurations><Platforms>$(Plats)</Platforms></PropertyGroup>
                    """)),
                (SliceChains.Project, Project("""
                    <ItemGroup Condition="'$(Configuration)' == 'Checked' and '$(Platform)' == 'ARM64'"><ProjectReference Include="..\Lib1\Lib1.csproj" /></ItemGroup>
                    """)),
            ],
            ["86 imported condition"] =
            [
                ("Directory.Build.props", Plain("""<PropertyGroup Condition="'$(TargetFramework)' == 'net472'"><UseC>true</UseC></PropertyGroup>""")),
                (SliceChains.Project, Project("""
                    <PropertyGroup><TargetFrameworks>net8.0;net472</TargetFrameworks></PropertyGroup>
                    <ItemGroup Condition="'$(UseC)' == 'true'"><ProjectReference Include="..\Lib1\Lib1.csproj" /></ItemGroup>
                    <ItemGroup Condition="'$(UseC)' != 'true'"><ProjectReference Include="..\Lib2\Lib2.csproj" /></ItemGroup>
                    """)),
            ],
        };

    private static string Project(string body)
    {
        return "<Project Sdk=\"Microsoft.NET.Sdk\">\n" + body + "\n</Project>\n";
    }

    private static string Plain(string body)
    {
        return "<Project>\n" + body + "\n</Project>\n";
    }
}
