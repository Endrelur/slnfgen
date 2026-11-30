using Shouldly;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Domain.Tests.Projects;

internal static class GraphFixture
{
    public static ProjectGraph Create(int projectCount, params (int Source, int Target)[] edges)
    {
        ProjectGraphBuilder builder = new();
        for (int id = 0; id < projectCount; id++)
        {
            builder.AddProject(PathFor(id)).IsSuccess.ShouldBeTrue();
        }

        foreach ((int source, int target) in edges)
        {
            builder.AddDependency(source: source, target: target).IsSuccess.ShouldBeTrue();
        }

        return builder.Build();
    }

    public static ProjectPath PathFor(int id)
    {
        return ProjectPath.From($"Project{id}/Project{id}.csproj");
    }
}
