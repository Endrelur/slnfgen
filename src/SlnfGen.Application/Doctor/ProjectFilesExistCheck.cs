using SlnfGen.Contracts.Doctor;
using SlnfGen.Contracts.FileSystem;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Application.Doctor;

/// <summary>
/// Reports each project that a solution lists but that is missing from disk, so that a stale solution is found before a
/// filter is generated from it.
/// </summary>
internal sealed class ProjectFilesExistCheck(IFileSystemProbe fileSystem) : IDoctorCheck
{
    private const string FindingId = "DOC021";

    /// <summary>
    /// Checks every project of every solution that could be read.
    /// </summary>
    /// <param name="context">The loaded context, whose solution lists this check reads.</param>
    /// <returns>One error per missing project, or one informational finding per solution whose projects all
    /// exist.</returns>
    public IReadOnlyList<Finding> Run(DoctorContext context)
    {
        List<Finding> findings = [];
        foreach (DoctorSolution solution in context.Solutions)
        {
            if (solution.Model.TryGetValue(out SolutionModel? model))
            {
                findings.AddRange(CheckProjects(model));
            }
        }

        return findings;
    }

    private List<Finding> CheckProjects(SolutionModel model)
    {
        List<Finding> findings = [];
        foreach (ProjectPath project in model.Projects)
        {
            string projectFullPath = ProjectPath.From(model.Directory).Combine(project.Value).Value;
            if (!fileSystem.FileExists(projectFullPath))
            {
                findings.Add(Missing(model.FullPath, project, projectFullPath));
            }
        }

        if (findings.Count == 0)
        {
            findings.Add(AllExist(model.FullPath, model.Projects.Count));
        }

        return findings;
    }

    private static Finding Missing(string solutionPath, ProjectPath project, string projectFullPath)
    {
        return new Finding(
            Id: FindingId,
            Severity: Severity.Error,
            Message: $"Project '{project}' is listed in solution '{solutionPath}' but does not exist at "
                + $"'{projectFullPath}'.",
            Hint: "Remove the project from the solution, or restore its project file.");
    }

    private static Finding AllExist(string solutionPath, int projectCount)
    {
        return new Finding(
            Id: FindingId,
            Severity: Severity.Info,
            Message: $"All {projectCount} project(s) of solution '{solutionPath}' exist.");
    }
}
