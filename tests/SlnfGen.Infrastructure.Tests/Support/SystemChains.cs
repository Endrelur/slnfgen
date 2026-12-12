namespace SlnfGen.Infrastructure.Tests.Support;

/// <summary>
/// Hand-made chains and project bodies whose operating-system reads a shared evaluation must not get wrong: findings that differ
/// by system, imports and framework lists that depend on it, values kept under some systems, and switches of the Directory.Build
/// files.
/// </summary>
internal static class SystemChains
{
    /// <summary>
    /// The shapes, by name: the content of Directory.Build.props and the body of the project. A run that shares the operating systems must
    /// give the references and findings of a run that evaluates each system on its own, and no more passes: the pass count is not pinned,
    /// because it depends on where the systems differ, and that is the engine's cost, not its result.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, (string Chain, string Body)> Shapes =
        new Dictionary<string, (string Chain, string Body)>(StringComparer.Ordinal)
        {
            ["undefined reads that differ by system"] =
            (
                """
                <PropertyGroup>
                  <X Condition="$([MSBuild]::IsOSPlatform('Windows'))">$(OnlyWindowsReads)</X>
                  <Y Condition="!$([MSBuild]::IsOSPlatform('Windows'))">$(OnlyUnixReads)-$(Shared)</Y>
                  <Z>$(Shared)</Z>
                </PropertyGroup>
                <ItemGroup><ProjectReference Include="$(MSBuildThisFileDirectory)src/Common/Common.csproj" Condition="'$(X)$(Y)$(Z)' != 'never'" /></ItemGroup>
                """,
                string.Empty
            ),
            ["an import under a condition that differs by system"] =
            (
                """
                <PropertyGroup><IsWin Condition="'$(OS)' == 'Windows_NT'">true</IsWin></PropertyGroup>
                <Import Project="eng/Windows.props" Condition="'$(IsWin)' == 'true'" />
                <ItemGroup><ProjectReference Include="$(MSBuildThisFileDirectory)src/Common/Common.csproj" Condition="'$(IsWin)' != 'x'" /></ItemGroup>
                """,
                string.Empty
            ),
            ["an unknown condition under one system only"] =
            (
                """
                <PropertyGroup><Odd Condition="$([MSBuild]::IsOSPlatform('Linux')) and $(Thing.NoSuchMember())">1</Odd></PropertyGroup>
                <ItemGroup><ProjectReference Include="$(MSBuildThisFileDirectory)src/Common/Common.csproj" Condition="'$([MSBuild]::IsOSPlatform(Windows))' != 'x'" /></ItemGroup>
                """,
                string.Empty
            ),
            ["an edge that only osx adds, from an imported file"] =
            (
                """
                <PropertyGroup><Mac Condition="$([MSBuild]::IsOSPlatform('OSX'))">true</Mac></PropertyGroup>
                <ItemGroup><ProjectReference Include="$(MSBuildThisFileDirectory)src/Mac/Mac.csproj" Condition="'$(Mac)' == 'true'" /></ItemGroup>
                """,
                string.Empty
            ),
            ["a framework list that depends on the system"] =
            (
                """
                <PropertyGroup Condition="$([MSBuild]::IsOSPlatform('Windows'))"><Extra>net472;</Extra></PropertyGroup>
                """,
                "<PropertyGroup><TargetFrameworks>$(Extra)net8.0</TargetFrameworks></PropertyGroup>\n"
                + "<ItemGroup><ProjectReference Include=\"../B/B.csproj\" Condition=\"'$(TargetFramework)' == 'net472'\" /></ItemGroup>"
            ),
            ["a framework entry whose undefined part depends on the system"] =
            (
                """
                <PropertyGroup><Prefix Condition="$([MSBuild]::IsOSPlatform('Windows'))"></Prefix></PropertyGroup>
                """,
                "<PropertyGroup><TargetFrameworks>$(Prefix)net8.0;net472</TargetFrameworks></PropertyGroup>\n"
                + "<ItemGroup><ProjectReference Include=\"../B/B.csproj\" Condition=\"'$(TargetFramework)' == 'net8.0'\" /></ItemGroup>"
            ),
            ["a body that reads the system and gets the same value everywhere"] =
            (
                string.Empty,
                "<PropertyGroup><Kind Condition=\"'$(OS)' == 'Windows_NT'\">same</Kind><Kind Condition=\"'$(OS)' != 'Windows_NT'\">same</Kind></PropertyGroup>\n"
                + "<ItemGroup><ProjectReference Include=\"../B/B.csproj\" Condition=\"'$(Kind)' == 'same'\" /></ItemGroup>"
            ),
            ["a body whose item reads the system"] =
            (
                string.Empty,
                "<ItemGroup><ProjectReference Include=\"../B/B.csproj\" Condition=\"$([System.OperatingSystem]::IsMacOS())\" /></ItemGroup>"
            ),
            ["a value that is assigned under one system and kept under the others"] =
            (
                """
                <PropertyGroup><Kept>first</Kept><Kept Condition="$([MSBuild]::IsOSUnixLike())">$(Kept)-unix</Kept><Kept>$(Kept.Replace('-unix', ''))</Kept></PropertyGroup>
                <ItemGroup><ProjectReference Include="$(MSBuildThisFileDirectory)src/Common/Common.csproj" Condition="'$(Kept)' == 'first'" /></ItemGroup>
                """,
                string.Empty
            ),
            ["a Directory.Build.targets switch that depends on the system"] =
            (
                """
                <PropertyGroup><ImportDirectoryBuildTargets Condition="'$(OS)' != 'Windows_NT'">false</ImportDirectoryBuildTargets></PropertyGroup>
                """,
                string.Empty
            ),
        };
}
