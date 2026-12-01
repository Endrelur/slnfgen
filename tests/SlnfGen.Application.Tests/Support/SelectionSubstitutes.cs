using NSubstitute;
using SlnfGen.Contracts.Filters;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Tests.Support;

/// <summary>
/// Creates selection substitutes for tests that check how the use case calls the selection.
/// </summary>
internal static class SelectionSubstitutes
{
    /// <summary>
    /// Creates a selection substitute that selects nothing and reports no findings.
    /// </summary>
    /// <returns>The substitute.</returns>
    public static ISelectionResolver SelectingNothing()
    {
        ISelectionResolver selection = Substitute.For<ISelectionResolver>();
        selection.Resolve(Arg.Any<FilterSpec>(), Arg.Any<ProjectGraph>())
            .Returns(Result.Success(new SelectionResult(new ProjectSet(0), [])));
        return selection;
    }
}
