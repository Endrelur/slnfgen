using NSubstitute;
using SlnfGen.Application.Diff;
using SlnfGen.Application.Generate;
using SlnfGen.Application.Selection;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Contracts.Filters;
using SlnfGen.Contracts.Progress;
using SlnfGen.Contracts.Projects;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Tests.Support;

/// <summary>
/// Wires the ports of the generate pipeline to substitutes that answer from registered solutions, projects and filter
/// files. The selection and diff are the real implementations, so tests describe generation end to end.
/// </summary>
internal sealed class GenerateTestBench
{
    /// <summary>
    /// Creates a bench whose substitutes answer from empty registries until a test registers something.
    /// </summary>
    public GenerateTestBench()
    {
        ProjectReaderFactory = FactoryReturning(ProjectReader);
        Solutions.BindReaders(SolutionReader, ProjectReader);
        Files.BindStore(FilterStore);
    }

    /// <summary>
    /// Gets the configuration loader substitute.
    /// </summary>
    public IConfigLoader ConfigLoader { get; } = Substitute.For<IConfigLoader>();

    /// <summary>
    /// Gets the solution reader substitute.
    /// </summary>
    public ISolutionReader SolutionReader { get; } = Substitute.For<ISolutionReader>();

    /// <summary>
    /// Gets the project reader substitute.
    /// </summary>
    public IProjectReferenceReader ProjectReader { get; } = Substitute.For<IProjectReferenceReader>();

    /// <summary>
    /// Gets the factory that creates a reader for each run. Every run gets the same substitute reader.
    /// </summary>
    public IProjectReferenceReaderFactory ProjectReaderFactory
    {
        get;
    }

    /// <summary>
    /// Makes every project read cancel the given source and then fail, as a user's cancellation does while projects are read.
    /// </summary>
    /// <param name="cancellation">The source that is cancelled by the first read.</param>
    public void CancelReadsWith(CancellationTokenSource cancellation)
    {
        ProjectReader
            .Read(Arg.Any<ProjectReadRequest>())
            .Returns(_ =>
            {
                cancellation.Cancel();
                return Result.Failure<ProjectReferences>(new Error(ErrorCode.ProjectUnreadable, "Cancelled while reading."));
            });
    }

    /// <summary>
    /// Gets the filter store substitute.
    /// </summary>
    public IFilterStore FilterStore { get; } = Substitute.For<IFilterStore>();

    /// <summary>
    /// Gets the progress reporter substitute.
    /// </summary>
    public IProgressReporter Progress { get; } = Substitute.For<IProgressReporter>();

    /// <summary>
    /// Gets the registry of solutions and project files that the reader substitutes answer from.
    /// </summary>
    public SolutionResponses Solutions { get; } = new();

    /// <summary>
    /// Gets the registry of filter files that the store substitute answers from and records writes to.
    /// </summary>
    public FilterFileResponses Files { get; } = new();

    /// <summary>
    /// Creates the use case under test from the bench's substitutes.
    /// </summary>
    /// <param name="selectionResolver">The selection to use; the real one when null.</param>
    /// <returns>The use case.</returns>
    public GenerateFiltersUseCase CreateUseCase(ISelectionResolver? selectionResolver = null)
    {
        return new GenerateFiltersUseCase(
            configLoader: ConfigLoader,
            solutionReader: SolutionReader,
            projectReferenceReaderFactory: ProjectReaderFactory,
            filterStore: FilterStore,
            selectionResolver: selectionResolver ?? new SelectionResolver(),
            filterDiffer: new FilterDiffer(),
            progressReporter: Progress);
    }

    /// <summary>
    /// Creates a factory substitute that hands out the same reader for every run.
    /// </summary>
    /// <param name="reader">The reader that every run gets.</param>
    /// <returns>The factory substitute.</returns>
    private static IProjectReferenceReaderFactory FactoryReturning(IProjectReferenceReader reader)
    {
        IProjectReferenceReaderFactory factory = Substitute.For<IProjectReferenceReaderFactory>();
        factory.Create(Arg.Any<bool>(), Arg.Any<bool>()).Returns(reader);
        return factory;
    }
}
