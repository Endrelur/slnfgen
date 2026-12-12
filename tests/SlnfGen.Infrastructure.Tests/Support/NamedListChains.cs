namespace SlnfGen.Infrastructure.Tests.Support;

/// <summary>
/// Hand-made repositories whose project reads named item lists, for the comparison of a sliced evaluation with one that keeps
/// every definition: each list item's condition reads a property that only an import defines, so the slice is right only when
/// the reads of a read list are relevant. The project is at <see cref="SliceChains.Project"/>.
/// </summary>
internal static class NamedListChains
{
    /// <summary>
    /// The property names that the repositories define and read. A run that treats every one of them as relevant cuts nothing.
    /// </summary>
    public static readonly string[] PropertyNames = ["UseL1", "UseShared", "UseSkip", "UseImported"];

    /// <summary>
    /// The repositories, by name, with the edges that the MSBuild rules give.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, (string[] Edges, (string Path, string Content)[] Files)> Repositories =
        new Dictionary<string, (string[] Edges, (string Path, string Content)[] Files)>(StringComparer.Ordinal)
        {
            ["89 body list read by an imported targets file"] =
            (
                ["Lib1/Lib1.csproj"],
                [
                    ("Directory.Build.props", Plain("<Import Project=\"eng/flags.props\" />")),
                    ("eng/flags.props", Plain("<PropertyGroup><UseL1>true</UseL1></PropertyGroup>")),
                    ("Directory.Build.targets", Plain("<Import Project=\"eng/Analyzers.targets\" />")),
                    ("eng/Analyzers.targets", Plain("<ItemGroup><ProjectReference Include=\"@(AnalyzerReference)\" /></ItemGroup>")),
                    (SliceChains.Project, Project("""<ItemGroup><AnalyzerReference Include="..\Lib1\Lib1.csproj" Condition="'$(UseL1)' == 'true'" /></ItemGroup>""")),
                ]
            ),
            ["list declared in a file that the body imports"] =
            (
                ["Lib3/Lib3.csproj"],
                [
                    ("Directory.Build.props", Plain("<Import Project=\"eng/flags.props\" />")),
                    ("eng/flags.props", Plain("<PropertyGroup><UseImported>true</UseImported></PropertyGroup>")),
                    ("App/lists.props", Plain("""<ItemGroup><Imported Include="..\Lib3\Lib3.csproj" Condition="'$(UseImported)' == 'true'" /></ItemGroup>""")),
                    (SliceChains.Project, Project("""
                        <Import Project="lists.props" />
                        <ItemGroup><ProjectReference Include="@(Imported)" /></ItemGroup>
                        """)),
                ]
            ),
            ["list of the chain read by the body"] =
            (
                ["Lib2/Lib2.csproj"],
                [
                    ("Directory.Build.props", Plain("""
                        <Import Project="eng/shared.props" />
                        <ItemGroup><Shared Include="..\Lib2\Lib2.csproj" Condition="'$(UseShared)' == 'true'" /></ItemGroup>
                        """)),
                    ("eng/shared.props", Plain("<PropertyGroup><UseShared>true</UseShared></PropertyGroup>")),
                    (SliceChains.Project, Project("<ItemGroup><ProjectReference Include=\"@(Shared)\" /></ItemGroup>")),
                ]
            ),
            ["exclude list of the chain with a Remove"] =
            (
                ["Lib2/Lib2.csproj", "Lib3/Lib3.csproj"],
                [
                    ("Directory.Build.props", Plain("""
                        <Import Project="eng/skip.props" />
                        <ItemGroup>
                          <Skip Include="..\Lib1\Lib1.csproj;..\Lib2\Lib2.csproj" />
                          <Skip Remove="..\Lib2\Lib2.csproj" Condition="'$(UseSkip)' == 'true'" />
                        </ItemGroup>
                        """)),
                    ("eng/skip.props", Plain("<PropertyGroup><UseSkip>true</UseSkip></PropertyGroup>")),
                    (SliceChains.Project, Project("""<ItemGroup><ProjectReference Include="..\Lib1\Lib1.csproj;..\Lib2\Lib2.csproj;..\Lib3\Lib3.csproj" Exclude="@(Skip)" /></ItemGroup>""")),
                ]
            ),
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
