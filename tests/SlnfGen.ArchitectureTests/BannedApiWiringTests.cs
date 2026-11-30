using Shouldly;
using SlnfGen.ArchitectureTests.Support;
using SlnfGen.TestSupport;
using System.Xml.Linq;
using Xunit;

namespace SlnfGen.ArchitectureTests;

/// <summary>
/// Checks that the banned API analyzer is wired into the layers that must not throw: the analyzer package is referenced by
/// every project through the shared build props, and the Domain, Contracts and Application projects each add the banned list
/// as an analyzer file. The list itself must ban the exception base type that the Result convention forbids.
/// </summary>
public sealed class BannedApiWiringTests
{
    private const string AnalyzerPackageName = "Microsoft.CodeAnalysis.BannedApiAnalyzers";
    private const string BannedListFileName = "BannedSymbols.txt";
    private const string ExceptionBanEntry = "T:System.Exception;";

    [Fact]
    public void SharedBuildPropsReferenceTheBannedApiAnalyzer()
    {
        var buildProps = XDocument.Load(RepositoryFiles.PathOf("Directory.Build.props"));

        MsBuildFiles.PackageReferenceNames(buildProps).Contains(AnalyzerPackageName, StringComparer.Ordinal).ShouldBeTrue();
    }

    [Theory]
    [InlineData("Domain")]
    [InlineData("Contracts")]
    [InlineData("Application")]
    public void LayerAddsTheBannedListAsAnAnalyzerFile(string layerName)
    {
        LayerInfo layer = Layers.Named(layerName);
        var project = XDocument.Load(layer.ProjectFilePath);

        string[] bannedListPaths = MsBuildFiles.AdditionalFileIncludes(project)
            .Where(include => string.Equals(Path.GetFileName(include), BannedListFileName, StringComparison.Ordinal))
            .Select(include => Path.GetFullPath(include, layer.SourceDirectory))
            .ToArray();

        bannedListPaths.ShouldBe([RepositoryFiles.PathOf(BannedListFileName)]);
    }

    [Fact]
    public void BannedListBansTheExceptionBaseType()
    {
        string[] bannedEntries = File.ReadAllLines(RepositoryFiles.PathOf(BannedListFileName));

        bannedEntries.ShouldContain(line => line.StartsWith(ExceptionBanEntry, StringComparison.Ordinal));
    }
}
