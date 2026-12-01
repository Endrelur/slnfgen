using NSubstitute;
using Shouldly;
using SlnfGen.Application.Diff;
using SlnfGen.Application.Generate;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Filters;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Application.Tests.Generate;

/// <summary>
/// Checks what generation does with an output path that the store refuses: a path that is not a regular file fails the run
/// with the output error in every mode, and a regular file that cannot be read is reported once and treated as missing.
/// </summary>
public sealed class FilterPersisterNonRegularTargetTests
{
    private const string OutputFile = "/repo/config/app.slnf";

    private static readonly ProjectPath OutputPath = ProjectPath.From(OutputFile);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Persist_TargetIsNotARegularFile_FailsWithOutputErrorInEveryMode(bool preview)
    {
        IFilterStore store = Substitute.For<IFilterStore>();
        store.Read(OutputFile).Returns(Result.Failure<SolutionFilter>(new Error(
            Code: ErrorCode.OutputWriteFailed,
            Message: $"Filter file '{OutputFile}' is a named pipe, not a regular file.",
            Path: OutputFile)));
        store.Write(OutputFile, Arg.Any<SolutionFilter>()).Returns(Result.Success(WriteOutcome.Written));

        Result<FilterRun> result = Persist(store, preview ? WriteMode.Preview : WriteMode.Write);

        Error error = ResultAssertions.ErrorOf(result);
        error.Code.ShouldBe(ErrorCode.OutputWriteFailed);
        error.Path.ShouldBe(OutputFile);
        store.DidNotReceive().Write(OutputFile, Arg.Any<SolutionFilter>());
    }

    [Fact]
    public void Persist_ExistingFileUnreadable_ReportsTheFileOnceAndTreatsItAsMissing()
    {
        IFilterStore store = Substitute.For<IFilterStore>();
        store.Read(OutputFile).Returns(Result.Failure<SolutionFilter>(new Error(
            Code: ErrorCode.FilterUnreadable,
            Message: $"Filter file '{OutputFile}' does not match the expected format.",
            Path: OutputFile)));

        FilterRun run = ResultAssertions.ValueOf(Persist(store, WriteMode.Preview));

        Finding finding = run.Findings.Single();
        finding.Id.ShouldBe("GEN004");
        finding.Message.Split(OutputFile).Length.ShouldBe(2);
        run.Outcome.Diff.Kind.ShouldBe(FilterChangeKind.New);
    }

    private static Result<FilterRun> Persist(IFilterStore store, WriteMode mode)
    {
        FilterPersister persister = new(store, new FilterDiffer());
        FilterSpec filter = FilterSpecBuilder.Named("App").Include("App").Build();
        var generated = SolutionFilter.Create("App.slnx", [ProjectPath.From("App/App.csproj")]);
        return persister.Persist(filter, OutputPath, generated, [], mode);
    }
}
