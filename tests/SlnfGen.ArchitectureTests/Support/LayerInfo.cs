using SlnfGen.TestSupport;
using System.Reflection;

namespace SlnfGen.ArchitectureTests.Support;

/// <summary>
/// Describes one layer of the solution: its short name, the project that builds it, and the assembly that the test process
/// loads for it, so that the rules can read its types and its generated documentation.
/// </summary>
/// <param name="Name">The short name of the layer, such as Domain.</param>
/// <param name="ProjectName">The name of the project, which is also its assembly name except for the Cli.</param>
/// <param name="Assembly">The assembly that the test process loaded for the layer.</param>
internal sealed record LayerInfo(string Name, string ProjectName, Assembly Assembly)
{
    /// <summary>
    /// Gets the namespace that every type of the layer lives in, such as SlnfGen.Domain.
    /// </summary>
    public string NamespaceRoot => "SlnfGen." + Name;

    /// <summary>
    /// Gets the folder that holds the source files of the layer.
    /// </summary>
    public string SourceDirectory => Path.Combine(RepositoryFiles.Root, "src", ProjectName);

    /// <summary>
    /// Gets the full path of the project file of the layer.
    /// </summary>
    public string ProjectFilePath => Path.Combine(SourceDirectory, ProjectName + ".csproj");

    /// <summary>
    /// Gets the full path of the generated XML documentation file that sits next to the layer's assembly.
    /// </summary>
    public string DocumentationFilePath => Path.ChangeExtension(Assembly.Location, ".xml");
}
