using Shouldly;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks the slice against a full evaluation. A project read with the slice keeps the same ProjectReference edges as the same
/// project read with every property name relevant, which cuts no definition. The chains are six written by hand and two hundred
/// generated from seeds, with property definitions, conditions on properties, imports, Choose elements and ItemGroups with
/// Include and Remove. The slicer keeps every definition when every name is relevant.
/// </summary>
public sealed class SliceDifferentialTests : IDisposable
{
    private const int GeneratedChains = 200;

    private readonly TempDirectory solution = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
    }

    public static TheoryData<string> HandWrittenChains()
    {
        var names = new TheoryData<string>();
        foreach (string name in SliceChains.HandWritten.Keys)
        {
            names.Add(name);
        }

        return names;
    }

    public static TheoryData<int> GeneratedSeeds()
    {
        var seeds = new TheoryData<int>();
        for (int seed = 0; seed < GeneratedChains; seed++)
        {
            seeds.Add(seed);
        }

        return seeds;
    }

    [Theory]
    [MemberData(nameof(HandWrittenChains))]
    public void HandWrittenChain_SlicedAndFullEvaluationGiveTheSameEdges(string name)
    {
        WriteChain(SliceChains.HandWritten[name]);

        AssertSameEdges(name);
    }

    [Theory]
    [MemberData(nameof(GeneratedSeeds))]
    public void GeneratedChain_SlicedAndFullEvaluationGiveTheSameEdges(int seed)
    {
        WriteChain(SliceChains.Generate(new SeededSequence((ulong)seed)));

        AssertSameEdges($"seed {seed}");
    }

    [Theory]
    [MemberData(nameof(GeneratedSeeds))]
    public void GeneratedChain_TheSlicerKeepsEveryDefinitionWhenEveryNameIsRelevant(int seed)
    {
        WriteChain(SliceChains.Generate(new SeededSequence((ulong)seed)));

        foreach (string file in new[] { "Directory.Build.targets", "Parts/Q1.targets", "Parts/Q2.targets" })
        {
            (List<string> full, List<string> kept) = SliceReads.Definitions(solution.PathOf(file));

            kept.ShouldBe(full, customMessage: $"seed {seed}, {file}");
        }
    }

    [Theory]
    [MemberData(nameof(HandWrittenChains))]
    public void HandWrittenChain_TheSlicerKeepsEveryDefinitionWhenEveryNameIsRelevant(string name)
    {
        WriteChain(SliceChains.HandWritten[name]);

        foreach (string file in new[] { "Directory.Build.targets", "Parts/Q1.targets", "Parts/Q2.targets" })
        {
            if (!File.Exists(solution.PathOf(file)))
            {
                continue;
            }

            (List<string> full, List<string> kept) = SliceReads.Definitions(solution.PathOf(file));

            kept.ShouldBe(full, customMessage: $"{name}, {file}");
        }
    }

    public static TheoryData<string> DimensionRepositories()
    {
        var names = new TheoryData<string>();
        foreach (string name in DimensionChains.Repositories.Keys)
        {
            names.Add(name);
        }

        return names;
    }

    [Theory]
    [MemberData(nameof(DimensionRepositories))]
    public void DimensionRepository_SlicedAndFullEvaluationGiveTheSameEdges_ForEveryFramework(string name)
    {
        // Scenario 85: the project is evaluated per framework in both runs, and every evaluation keeps the same references.
        WriteChain(DimensionChains.Repositories[name]);

        List<string> sliced = SliceReads.Edges(solution.FullPath, allPropertyNames: null);
        List<string> full = SliceReads.Edges(solution.FullPath, DimensionChains.PropertyNames);

        sliced.ShouldNotBeEmpty(name);
        full.ShouldBe(sliced, customMessage: name);
    }

    public static TheoryData<string> NamedListRepositories()
    {
        var names = new TheoryData<string>();
        foreach (string name in NamedListChains.Repositories.Keys)
        {
            names.Add(name);
        }

        return names;
    }

    [Theory]
    [MemberData(nameof(NamedListRepositories))]
    public void NamedListRepository_SlicedAndFullEvaluationGiveTheSameEdges(string name)
    {
        // A list item's condition reads a property that only an import defines: the slice keeps that import because the list
        // is read by a ProjectReference, so the sliced edges are the full edges and the MSBuild rules' edges.
        (string[] edges, (string Path, string Content)[] files) = NamedListChains.Repositories[name];
        WriteChain(files);

        List<string> sliced = SliceReads.Edges(solution.FullPath, allPropertyNames: null);
        List<string> full = SliceReads.Edges(solution.FullPath, NamedListChains.PropertyNames);

        sliced.ShouldBeSamePathsAs(edges);
        full.ShouldBe(sliced, customMessage: name);
    }

    [Fact]
    public void GeneratedChains_IncludeEdgesOftenEnough_ToMakeTheComparisonMeaningful()
    {
        int withEdges = 0;
        for (int seed = 0; seed < GeneratedChains; seed++)
        {
            WriteChain(SliceChains.Generate(new SeededSequence((ulong)seed)));
            if (SliceReads.Edges(solution.FullPath, allPropertyNames: null).Count > 0)
            {
                withEdges++;
            }
        }

        withEdges.ShouldBeGreaterThan(GeneratedChains / 2);
    }

    /// <summary>
    /// Reads the project with the slice and with every property name relevant, and compares the edges.
    /// </summary>
    /// <param name="name">The name of the chain, for the message.</param>
    private void AssertSameEdges(string name)
    {
        List<string> sliced = SliceReads.Edges(solution.FullPath, allPropertyNames: null);
        List<string> full = SliceReads.Edges(solution.FullPath, SliceChains.PropertyNames);

        full.ShouldBe(sliced, customMessage: name);
    }

    /// <summary>
    /// Writes the library projects that the chains reference, and the files of one chain.
    /// </summary>
    /// <param name="files">The path and content of each file of the chain.</param>
    private void WriteChain(IEnumerable<(string Path, string Content)> files)
    {
        foreach (string lib in new[] { "Lib1", "Lib2", "Lib3" })
        {
            foreach (string other in new[] { "Lib1", "Lib2", "Lib3" })
            {
                solution.WriteText($"{lib}/{other}.csproj", ProjectXml.Document());
            }
        }

        foreach ((string path, string content) in files)
        {
            solution.WriteText(path, content);
        }
    }
}
