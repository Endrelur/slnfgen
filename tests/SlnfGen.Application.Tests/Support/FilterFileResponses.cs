using NSubstitute;
using SlnfGen.Contracts.Filters;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Tests.Support;

/// <summary>
/// Holds the filter files that exist on disk and the outcome of each write, and records every write the use case makes.
/// </summary>
internal sealed class FilterFileResponses
{
    private readonly Dictionary<string, Result<SolutionFilter>> storedFilters = [];
    private readonly Dictionary<string, Result<WriteOutcome>> writeResults = [];
    private readonly List<(string Path, SolutionFilter Filter)> writes = [];

    /// <summary>
    /// Gets every write call the use case made, in call order, with the path it wrote to.
    /// </summary>
    public IReadOnlyList<(string Path, SolutionFilter Filter)> Writes => writes;

    /// <summary>
    /// Makes the filter store substitute answer from these files and record its writes.
    /// </summary>
    /// <param name="filterStore">The filter store substitute.</param>
    public void BindStore(IFilterStore filterStore)
    {
        filterStore.Read(Arg.Any<string>()).Returns(call => Read(call.Arg<string>()));
        filterStore.Write(Arg.Any<string>(), Arg.Any<SolutionFilter>())
            .Returns(call => Write(call.ArgAt<string>(0), call.ArgAt<SolutionFilter>(1)));
    }

    /// <summary>
    /// Places a filter file on disk.
    /// </summary>
    /// <param name="path">The full path of the filter file.</param>
    /// <param name="filter">The filter the file contains.</param>
    public void Store(string path, SolutionFilter filter)
    {
        storedFilters[path] = Result.Success(filter);
    }

    /// <summary>
    /// Makes reading one filter file fail with a error other than a missing file.
    /// </summary>
    /// <param name="path">The full path of the filter file.</param>
    /// <param name="error">The failure the store returns.</param>
    public void StoreUnreadable(string path, Error error)
    {
        storedFilters[path] = Result.Failure<SolutionFilter>(error);
    }

    /// <summary>
    /// Makes writing one filter file fail.
    /// </summary>
    /// <param name="path">The full path of the filter file.</param>
    /// <param name="error">The failure the store returns.</param>
    public void FailWriteTo(string path, Error error)
    {
        writeResults[path] = Result.Failure<WriteOutcome>(error);
    }

    /// <summary>
    /// Makes writing one filter file report an outcome other than the default.
    /// </summary>
    /// <param name="path">The full path of the filter file.</param>
    /// <param name="outcome">The outcome the store reports.</param>
    public void ReportWriteOutcome(string path, WriteOutcome outcome)
    {
        writeResults[path] = Result.Success(outcome);
    }

    /// <summary>
    /// Answers a read with the stored filter, or with a not-found failure.
    /// </summary>
    /// <param name="path">The full path the use case asked for.</param>
    /// <returns>The stored result, or a missing-file failure.</returns>
    public Result<SolutionFilter> Read(string path)
    {
        if (storedFilters.TryGetValue(path, out Result<SolutionFilter>? stored))
        {
            return stored;
        }

        var error = new Error(Code: ErrorCode.FilterNotFound, Message: $"No filter file at '{path}'.", Path: path);
        return Result.Failure<SolutionFilter>(error);
    }

    /// <summary>
    /// Records a write and answers it with the configured outcome, which is Written unless a test says otherwise.
    /// </summary>
    /// <param name="path">The full path the use case wrote to.</param>
    /// <param name="filter">The content the use case wrote.</param>
    /// <returns>The configured result.</returns>
    public Result<WriteOutcome> Write(string path, SolutionFilter filter)
    {
        writes.Add((path, filter));
        if (writeResults.TryGetValue(path, out Result<WriteOutcome>? configured))
        {
            return configured;
        }

        return Result.Success(WriteOutcome.Written);
    }
}
