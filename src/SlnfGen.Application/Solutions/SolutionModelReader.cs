using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Solutions;

/// <summary>
/// Reads each distinct solution once, and drops repeated project entries so that a project is identified by its path
/// alone.
/// </summary>
internal sealed class SolutionModelReader(ISolutionReader solutionReader)
{
    /// <summary>
    /// Reads every solution in the list.
    /// </summary>
    /// <param name="solutionPaths">The full path of each solution. The caller removes repeated paths.</param>
    /// <returns>The solution models keyed by path, or the failure of the first solution that cannot be read.</returns>
    public Result<IReadOnlyDictionary<ProjectPath, SolutionModel>> ReadAll(IReadOnlyList<ProjectPath> solutionPaths)
    {
        Dictionary<ProjectPath, SolutionModel> models = [];
        foreach (ProjectPath solutionPath in solutionPaths)
        {
            Result<SolutionModel> read = solutionReader.Read(solutionPath.Value);
            if (!read.TryGetValue(out SolutionModel? model))
            {
                read.TryGetError(out Error readError);
                return Result.Failure<IReadOnlyDictionary<ProjectPath, SolutionModel>>(readError);
            }

            models.Add(solutionPath, WithDistinctProjects(model));
        }

        return Result.Success<IReadOnlyDictionary<ProjectPath, SolutionModel>>(models);
    }

    private static SolutionModel WithDistinctProjects(SolutionModel model)
    {
        return model with
        {
            Projects = model.Projects.Distinct().ToList(),
        };
    }
}
