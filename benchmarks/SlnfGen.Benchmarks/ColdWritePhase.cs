using SlnfGen.Contracts.Filters;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Filters;

namespace SlnfGen.Benchmarks;

/// <summary>
/// The cold file phases of a run: read the filter files that a previous run left, then write each filter to a scratch
/// folder beside the configuration file.
/// </summary>
internal static class ColdWritePhase
{
    /// <summary>
    /// Reads the existing filter files, writes every filter, and prints the phase timings.
    /// </summary>
    /// <param name="filters">The composed filter content.</param>
    /// <param name="configPath">The configuration file, whose folder holds the scratch output.</param>
    /// <param name="clock">Prints the phase timings.</param>
    public static void Run(IReadOnlyList<SolutionFilter> filters, string configPath, PhaseClock clock)
    {
        var store = new SlnfFileStore();
        string folder = Path.Combine(Path.GetDirectoryName(configPath)!, "probe-filters");
        Directory.CreateDirectory(folder);
        for (int index = 0; index < filters.Count; index++)
        {
            _ = store.Read(Path.Combine(folder, index + ".slnf"));
        }

        clock.Mark("read existing (4 filters)");
        for (int index = 0; index < filters.Count; index++)
        {
            Result<WriteOutcome> written = store.Write(Path.Combine(folder, index + ".slnf"), filters[index]);
            _ = written;
        }

        clock.Mark("write (4 filters)");
    }
}
