using SlnfGen.TestSupport;
using System.Text.Json;

namespace SlnfGen.IntegrationTests.Accuracy;

/// <summary>
/// Reads the sample lists in docs/data/accuracy-samples.json. The file also feeds the benchmark statistics.
/// </summary>
internal static class AccuracySamples
{
    private const string FileName = "accuracy-samples.json";

    /// <summary>
    /// Reads the sample list of one repository.
    /// </summary>
    /// <param name="repository">The name of the repository, such as garnet.</param>
    /// <returns>The solution and the samples.</returns>
    public static AccuracyRepository Of(string repository)
    {
        string path = Path.Combine(RepositoryFiles.Root, "docs", "data", FileName);
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        JsonElement entry = document.RootElement.GetProperty(repository);
        string solution = entry.GetProperty("solution").GetString() ?? string.Empty;
        var samples = new List<AccuracySample>();
        foreach (JsonElement sample in entry.GetProperty("samples").EnumerateArray())
        {
            samples.Add(new AccuracySample(
                Project: sample.GetProperty("project").GetString() ?? string.Empty,
                Kind: sample.GetProperty("kind").GetString() ?? string.Empty,
                Reason: sample.GetProperty("reason").GetString() ?? string.Empty));
        }

        return new AccuracyRepository(solution, samples);
    }
}
