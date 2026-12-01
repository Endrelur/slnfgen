using NSubstitute;
using SlnfGen.Contracts.Projects;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Tests.Support;

/// <summary>
/// Registers solutions and their project files once, and wires the solution and project reader substitutes to answer
/// from those registrations.
/// </summary>
internal sealed class SolutionResponses
{
    private readonly SolutionRegistry solutions = new();
    private readonly ProjectRegistry projects = new();

    /// <summary>
    /// Gets or sets the longest time a project read may take, so that parallel tests see reads finish out of order.
    /// </summary>
    public int MaxReadDelayMilliseconds
    {
        get => projects.MaxReadDelayMilliseconds;
        set => projects.MaxReadDelayMilliseconds = value;
    }

    /// <summary>
    /// Makes the reader substitutes answer from these registrations.
    /// </summary>
    /// <param name="solutionReader">The solution reader substitute.</param>
    /// <param name="projectReader">The project reader substitute.</param>
    public void BindReaders(ISolutionReader solutionReader, IProjectReferenceReader projectReader)
    {
        solutionReader.Read(Arg.Any<string>()).Returns(call => solutions.Read(call.Arg<string>()));
        projectReader.Read(Arg.Any<ProjectReadRequest>())
            .Returns(call => projects.Read(call.Arg<ProjectReadRequest>()));
    }

    /// <summary>
    /// Registers a solution and the read result of each of its projects.
    /// </summary>
    /// <param name="solution">The solution to register.</param>
    public void Add(SolutionFixture solution)
    {
        solutions.Register(solution);
        projects.Register(solution);
    }

    /// <summary>
    /// Makes reading one solution fail.
    /// </summary>
    /// <param name="fullPath">The full path of the solution.</param>
    /// <param name="error">The failure the reader returns.</param>
    public void Fail(string fullPath, Error error)
    {
        solutions.Fail(fullPath, error);
    }
}
