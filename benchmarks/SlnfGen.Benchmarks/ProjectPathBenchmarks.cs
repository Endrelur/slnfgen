using BenchmarkDotNet.Attributes;
using SlnfGen.Domain.Projects;
using System.Diagnostics.CodeAnalysis;

namespace SlnfGen.Benchmarks;

/// <summary>
/// Measures the path operations that run for every project: normalising the text of a path, joining it to a folder, and
/// expressing it relative to the solution folder. Each input is a path shape that the fixtures produce.
/// </summary>
[MemoryDiagnoser]
[SuppressMessage("Design", "CA1515", Justification = "BenchmarkDotNet generates a runner that refers to each benchmark class, so the class must be public.")]
public class ProjectPathBenchmarks
{
    private const string WindowsStyle = "src\\Components\\App\\App.csproj";
    private const string ParentSegments = "..\\..\\Shared\\Lib\\Lib.csproj";
    private const string FolderText = "/home/dev/repo/src/Components/App";
    private const string SolutionFolderText = "/home/dev/repo";
    private const string OtherCaseText = "/HOME/DEV/REPO/SRC/COMPONENTS/APP/APP.CSPROJ";

    private static readonly ProjectPath Folder = ProjectPath.From(FolderText);
    private static readonly ProjectPath SolutionFolder = ProjectPath.From(SolutionFolderText);
    private static readonly ProjectPath FirstPath = ProjectPath.From(FolderText + "/App.csproj");
    private static readonly ProjectPath SecondPath = ProjectPath.From(OtherCaseText);

    /// <summary>
    /// Normalises a Windows-style path: separators are unified and empty and dot segments are removed.
    /// </summary>
    /// <returns>The normalised text.</returns>
    [Benchmark]
    public string FromWindowsStyle()
    {
        return ProjectPath.From(WindowsStyle).Value;
    }

    /// <summary>
    /// Joins a relative path with parent segments to a folder, which resolves the <c>..</c> segments.
    /// </summary>
    /// <returns>The resolved text.</returns>
    [Benchmark]
    public string CombineWithParents()
    {
        return Folder.Combine(ParentSegments).Value;
    }

    /// <summary>
    /// Expresses one project path relative to the solution folder, which is what each reference needs.
    /// </summary>
    /// <returns>The relative text.</returns>
    [Benchmark]
    public string RelativeToSolution()
    {
        return ProjectPath.Relative(SolutionFolder, Folder.Combine(ParentSegments)).Value;
    }

    /// <summary>
    /// Compares two paths that differ only by case, which is how a reference and a solution entry usually meet.
    /// </summary>
    /// <returns>True when the paths are equal.</returns>
    [Benchmark]
    public bool EqualsIgnoringCase()
    {
        return FirstPath.Equals(SecondPath);
    }

    /// <summary>
    /// Computes the hash of a path, which every dictionary lookup on a path pays.
    /// </summary>
    /// <returns>The hash code.</returns>
    [Benchmark]
    public int HashOfPath()
    {
        return FirstPath.GetHashCode();
    }
}
