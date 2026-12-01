using SlnfGen.TestSupport;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;

namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Writes sample repositories into a temporary folder: solution files in both formats, project files with the references they
/// declare, configuration files, and a layered sample of sixty projects. End-to-end tests describe their repository through
/// this builder, so the on-disk layout is written in one place.
/// </summary>
internal sealed class SampleRepositoryBuilder(TempDirectory folder)
{
    /// <summary>
    /// The name of the configuration file that the commands discover by default.
    /// </summary>
    public const string DefaultConfigFileName = "slnfgen.json";

    /// <summary>
    /// The names of the four layers of the layered sample, from the innermost to the outermost.
    /// </summary>
    public static readonly string[] LayerNames = ["Core", "Services", "Api", "App"];

    /// <summary>
    /// The number of projects in each layer of the layered sample.
    /// </summary>
    public const int ProjectsPerLayer = 15;

    /// <summary>
    /// Gets the full path of the folder that holds the repository.
    /// </summary>
    public string Root => folder.FullPath;

    /// <summary>
    /// Gets the full path of the default configuration file.
    /// </summary>
    public string ConfigPath => Path.Combine(folder.FullPath, DefaultConfigFileName);

    /// <summary>
    /// Writes a project file that declares the given references exactly as they are written, so that a test can use any
    /// separator and any letter case.
    /// </summary>
    /// <param name="relativePath">The path of the project file, relative to the repository.</param>
    /// <param name="referenceIncludes">The Include value of each ProjectReference, in order.</param>
    /// <returns>This builder, for chaining.</returns>
    public SampleRepositoryBuilder WriteProject(string relativePath, params string[] referenceIncludes)
    {
        IEnumerable<XElement> references = referenceIncludes.Select(
            include => new XElement("ProjectReference", new XAttribute("Include", include)));
        var itemGroup = new XElement("ItemGroup", references);
        var project = new XElement("Project", new XAttribute("Sdk", "Microsoft.NET.Sdk"), itemGroup);
        folder.WriteText(relativePath, project.ToString());
        return this;
    }

    /// <summary>
    /// Writes an XML solution (.slnx) that lists the given project paths in order.
    /// </summary>
    /// <param name="fileName">The name of the solution file, at the repository root.</param>
    /// <param name="projectPaths">The project paths, relative to the solution folder, with forward slashes.</param>
    /// <returns>This builder, for chaining.</returns>
    public SampleRepositoryBuilder WriteXmlSolution(string fileName, params string[] projectPaths)
    {
        IEnumerable<XElement> projects = projectPaths.Select(
            path => new XElement("Project", new XAttribute("Path", path)));
        folder.WriteText(fileName, new XElement("Solution", projects).ToString());
        return this;
    }

    /// <summary>
    /// Writes a classic solution (.sln) that lists the given project paths in order, with backslashes as Visual Studio writes
    /// them.
    /// </summary>
    /// <param name="fileName">The name of the solution file, at the repository root.</param>
    /// <param name="projectPaths">The project paths, relative to the solution folder, with forward slashes.</param>
    /// <returns>This builder, for chaining.</returns>
    public SampleRepositoryBuilder WriteClassicSolution(string fileName, params string[] projectPaths)
    {
        var lines = new List<string> { "Microsoft Visual Studio Solution File, Format Version 12.00" };
        foreach (string projectPath in projectPaths)
        {
            string name = Path.GetFileNameWithoutExtension(projectPath);
            string windowsPath = projectPath.Replace('/', '\\');
            string projectTypeGuid = "{9A19103F-16F7-4668-BE54-9A1E7A4F7556}";
            lines.Add($"Project(\"{projectTypeGuid}\") = \"{name}\", \"{windowsPath}\", \"{ClassicGuid(name)}\"");
            lines.Add("EndProject");
        }

        lines.Add("Global");
        lines.Add("EndGlobal");
        folder.WriteText(fileName, string.Join("\n", lines) + "\n");
        return this;
    }

    /// <summary>
    /// Writes a configuration file at the given relative path.
    /// </summary>
    /// <param name="json">The configuration text.</param>
    /// <param name="relativePath">The path of the configuration file, relative to the repository.</param>
    /// <returns>The full path of the written file.</returns>
    public string WriteConfig(string json, string relativePath = DefaultConfigFileName)
    {
        return folder.WriteText(relativePath, json);
    }

    /// <summary>
    /// Reads a file that a generate run wrote, relative to the repository.
    /// </summary>
    /// <param name="relativePath">The path of the file, relative to the repository.</param>
    /// <returns>The text of the file.</returns>
    public string ReadText(string relativePath)
    {
        return File.ReadAllText(Path.Combine(folder.FullPath, relativePath));
    }

    /// <summary>
    /// Reads the bytes of a file that a generate run wrote, relative to the repository.
    /// </summary>
    /// <param name="relativePath">The path of the file, relative to the repository.</param>
    /// <returns>The bytes of the file.</returns>
    public byte[] ReadBytes(string relativePath)
    {
        return File.ReadAllBytes(Path.Combine(folder.FullPath, relativePath));
    }

    /// <summary>
    /// Removes every filter file at the repository root, so that the next run writes each of them again.
    /// </summary>
    public void DeleteFilters()
    {
        foreach (string filterPath in Directory.EnumerateFiles(folder.FullPath, "*.slnf"))
        {
            File.Delete(filterPath);
        }
    }

    /// <summary>
    /// Gets the relative path of a project in the layered sample, such as src/Api/Api03/Api03.csproj.
    /// </summary>
    /// <param name="layerName">The layer that holds the project.</param>
    /// <param name="index">The one-based position of the project in its layer.</param>
    /// <returns>The relative path with forward slashes.</returns>
    public static string LayeredProjectPath(string layerName, int index)
    {
        string name = LayeredProjectName(layerName, index);
        return $"src/{layerName}/{name}/{name}.csproj";
    }

    /// <summary>
    /// Writes the layered sample: four layers of fifteen projects, where each project references two projects of the layer
    /// below it, so that the dependency closure of a project spans the layers beneath it.
    /// </summary>
    /// <param name="solutionFileName">The name of the XML solution file that lists every project.</param>
    /// <returns>This builder, for chaining.</returns>
    public SampleRepositoryBuilder WriteLayeredSample(string solutionFileName)
    {
        var solutionPaths = new List<string>();
        for (int layerPosition = 0; layerPosition < LayerNames.Length; layerPosition++)
        {
            for (int index = 1; index <= ProjectsPerLayer; index++)
            {
                string layerName = LayerNames[layerPosition];
                string relativePath = LayeredProjectPath(layerName, index);
                WriteProject(relativePath, LayeredReferences(layerPosition, index));
                solutionPaths.Add(relativePath);
            }
        }

        return WriteXmlSolution(solutionFileName, [.. solutionPaths]);
    }

    private static string LayeredProjectName(string layerName, int index)
    {
        return layerName + index.ToString("D2", CultureInfo.InvariantCulture);
    }

    private static string[] LayeredReferences(int layerPosition, int index)
    {
        if (layerPosition == 0)
        {
            return [];
        }

        string lowerLayer = LayerNames[layerPosition - 1];
        int nextIndex = index == ProjectsPerLayer ? 1 : index + 1;
        return
        [
            LayeredReferenceInclude(lowerLayer, index),
            LayeredReferenceInclude(lowerLayer, nextIndex),
        ];
    }

    private static string LayeredReferenceInclude(string layerName, int index)
    {
        string name = LayeredProjectName(layerName, index);
        return $"..\\..\\{layerName}\\{name}\\{name}.csproj";
    }

    private static string ClassicGuid(string projectName)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(projectName));
        return "{" + new Guid(hash.AsSpan(0, 16)).ToString("D", CultureInfo.InvariantCulture) + "}";
    }
}
