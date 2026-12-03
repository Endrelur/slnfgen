using SlnfGen.Contracts.Configuration;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Projects;
using SlnfGen.Infrastructure.Projects.Evaluation;
using SlnfGen.TestSupport;
using static SlnfGen.Infrastructure.Tests.Support.EvaluatedReads;

namespace SlnfGen.Infrastructure.Tests.Support;

/// <summary>
/// The O14 repository of the design (G4) and a package folder outside it: global.json pins Arcade, Directory.Build.props imports
/// its Sdk.props, and A references B only when NetCurrent is net12.0, a name that only Arcade defines.
/// </summary>
internal sealed class MSBuildSdkRepository : IDisposable
{
    /// <summary>
    /// The SDK that the repository pins.
    /// </summary>
    public const string Arcade = "Microsoft.DotNet.Arcade.Sdk";

    /// <summary>
    /// The folder of the SDK in the package folder: the id in lower case, as NuGet writes it.
    /// </summary>
    public const string ArcadeFolder = "microsoft.dotnet.arcade.sdk";

    /// <summary>
    /// The version that global.json pins.
    /// </summary>
    public const string Version = "12.0.0-beta.26578.109";

    /// <summary>
    /// The project that every test reads.
    /// </summary>
    public const string Project = "A/A.csproj";

    /// <summary>
    /// The item group of A that references B under NetCurrent.
    /// </summary>
    public const string ReferenceToB =
        "<ItemGroup Condition=\"'$(NetCurrent)' == 'net12.0'\"><ProjectReference Include=\"../B/B.csproj\" /></ItemGroup>";

    /// <summary>
    /// Writes the repository.
    /// </summary>
    public MSBuildSdkRepository()
    {
        Solution.WriteText("global.json", GlobalJson(Arcade, Version));
        Solution.WriteText("Directory.Build.props", PlainFile($"<Import Project=\"Sdk.props\" Sdk=\"{Arcade}\" />"));
        Solution.WriteText(Project, SdkProject(ReferenceToB));
        Solution.WriteText("B/B.csproj", SdkProject(string.Empty));
    }

    /// <summary>
    /// Gets the folder of the repository.
    /// </summary>
    public TempDirectory Solution { get; } = new();

    /// <summary>
    /// Gets the package folder, outside the repository.
    /// </summary>
    public TempDirectory Packages { get; } = new();

    /// <summary>
    /// Removes both folders.
    /// </summary>
    public void Dispose()
    {
        Solution.Dispose();
        Packages.Dispose();
    }

    /// <summary>
    /// Gets the properties that turn the option on with the package folder.
    /// </summary>
    /// <returns>The properties.</returns>
    public IReadOnlyDictionary<string, string> OptionOn()
    {
        return Properties((SlnfGenConfig.MSBuildSdksFolderProperty, Packages.FullPath));
    }

    /// <summary>
    /// Gets the configured properties with the option on and no package folder in the config (the NuGet default).
    /// </summary>
    /// <returns>The properties.</returns>
    public static IReadOnlyDictionary<string, string> OptionOnWithTheDefaultFolder()
    {
        return Properties((SlnfGenConfig.MSBuildSdksFolderProperty, string.Empty));
    }

    /// <summary>
    /// Reads A in a run of its own.
    /// </summary>
    /// <param name="properties">The configured properties, or null for none.</param>
    /// <returns>The references of A.</returns>
    public ProjectReferences Read(IReadOnlyDictionary<string, string>? properties)
    {
        return ReadWith(new EvaluationRun(), properties);
    }

    /// <summary>
    /// Reads A in a given run.
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="properties">The configured properties, or null for none.</param>
    /// <returns>The references of A.</returns>
    public ProjectReferences ReadWith(EvaluationRun run, IReadOnlyDictionary<string, string>? properties)
    {
        var reader = new ProjectReferenceReader(new ImportIndex(), run, followImports: true);
        var request = new ProjectReadRequest(
            SolutionDirectory: Solution.FullPath,
            Project: ProjectPath.From(Project),
            Properties: properties ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
        return ResultAssertions.ValueOf(reader.Read(request));
    }

    /// <summary>
    /// Writes a small Arcade package of a version: Sdk.props imports ../tools/TargetFrameworkDefaults.props, which defines NetCurrent.
    /// </summary>
    /// <param name="version">The version folder.</param>
    public void WriteArcade(string version)
    {
        WritePackageFile(version, "sdk/Sdk.props", PlainFile(
            "<Import Project=\"$(MSBuildThisFileDirectory)../tools/TargetFrameworkDefaults.props\" />"));
        WritePackageFile(version, "tools/TargetFrameworkDefaults.props", PlainFile(
            "<PropertyGroup><NetCurrent>net12.0</NetCurrent></PropertyGroup>"));
    }

    /// <summary>
    /// Writes a file of the Arcade package, in the folder that NuGet uses: the id in lower case, then the version.
    /// </summary>
    /// <param name="version">The version folder.</param>
    /// <param name="relative">The path below the version folder.</param>
    /// <param name="text">The text.</param>
    public void WritePackageFile(string version, string relative, string text)
    {
        Packages.WriteText($"{ArcadeFolder}/{version}/{relative}", text);
    }

    /// <summary>
    /// Gets the full path of a path below the Arcade package's folder.
    /// </summary>
    /// <param name="relative">The path below the package's folder, such as the version.</param>
    /// <returns>The full path.</returns>
    public string PackagePath(string relative)
    {
        return Path.Combine(Packages.FullPath, ArcadeFolder, relative);
    }

    /// <summary>
    /// Gets every entry of the package folder with its last write time.
    /// </summary>
    /// <returns>The entries.</returns>
    public Dictionary<string, DateTime> PackageSnapshot()
    {
        return Directory.EnumerateFileSystemEntries(Packages.FullPath, "*", SearchOption.AllDirectories)
            .ToDictionary(path => path, File.GetLastWriteTimeUtc, StringComparer.Ordinal);
    }

    /// <summary>
    /// Makes the text of a global.json that pins one SDK.
    /// </summary>
    /// <param name="id">The SDK.</param>
    /// <param name="version">The version text.</param>
    /// <returns>The JSON text.</returns>
    public static string GlobalJson(string id, string version)
    {
        return $"{{ \"sdk\": {{ \"version\": \"10.0.100\" }}, \"msbuild-sdks\": {{ \"{id}\": \"{version}\" }} }}";
    }
}
