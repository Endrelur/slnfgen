using Microsoft.VisualStudio.SolutionPersistence.Serializer;
using LibrarySolution = Microsoft.VisualStudio.SolutionPersistence.Model.SolutionModel;

namespace SlnfGen.Infrastructure.Tests.Support;

/// <summary>
/// Reads a <c>.slnx</c> file with the Microsoft solution library. Tests use it as the oracle that slnfgen's own reader is
/// compared with. It is not used by the product for <c>.slnx</c> files.
/// </summary>
internal static class SolutionLibraryOracle
{
    /// <summary>
    /// Lists the Path of each project that the library reads from a <c>.slnx</c> file, in the order it reports them.
    /// </summary>
    /// <param name="solutionPath">The full path of the solution file.</param>
    /// <returns>The project paths as the library gives them, without the solution folders.</returns>
    public static IReadOnlyList<string> ProjectPaths(string solutionPath)
    {
        using FileStream stream = File.OpenRead(solutionPath);
        return ProjectPathsOf(stream);
    }

    // The library reads the stream asynchronously, so the wait is here, where the stream is still open.
    private static List<string> ProjectPathsOf(Stream stream)
    {
        LibrarySolution library = SolutionSerializers.SlnXml.OpenAsync(stream, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        return library.SolutionProjects.Select(project => project.FilePath).ToList();
    }
}
