using Shouldly;
using SlnfGen.Cli.Rendering;
using SlnfGen.Cli.Rendering.Generate;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.Contracts.Generate;
using SlnfGen.Domain.Filters;
using System.Text.Json;
using Xunit;

namespace SlnfGen.Cli.Tests.Rendering;

/// <summary>
/// Checks that the generate JSON document parses and has the documented shape, with lower-case enum names.
/// </summary>
public sealed class GenerateJsonRendererTests
{
    private static readonly RenderOptions Options = new(Verbose: false, Quiet: false, ShowDiff: true, CheckOnly: false);

    [Fact]
    public void Generate_WritesTheDocumentedShape()
    {
        RawOutputCapture raw = new();
        GenerationReport report = ReportFixtures.ChangedWithWarning();

        new JsonGenerateReportRenderer(raw).Render(report, Options);

        JsonElement root = JsonElementOf(raw.Text);
        root.GetProperty("hasDrift").GetBoolean().ShouldBeTrue();
        JsonElement filter = root.GetProperty("filters")[0];
        filter.GetProperty("name").GetString().ShouldBe("backend");
        filter.GetProperty("change").GetString().ShouldBe("changed");
        filter.GetProperty("written").GetString().ShouldBe("written");
        filter.GetProperty("added")[0].GetString().ShouldBe("src/A/A.csproj");
        filter.GetProperty("removed")[0].GetString().ShouldBe("src/B/B.csproj");
        filter.GetProperty("solutionPathChanged").GetBoolean().ShouldBeFalse();
        JsonElement finding = root.GetProperty("findings")[0];
        finding.GetProperty("id").GetString().ShouldBe("GEN001");
        finding.GetProperty("severity").GetString().ShouldBe("warning");
        finding.GetProperty("hint").GetString().ShouldBe("Fix it.");
    }

    [Fact]
    public void Generate_ForAPreview_WritesNullForWritten()
    {
        RawOutputCapture raw = new();
        GenerationReport report = ReportFixtures.Single(ReportFixtures.Outcome("backend", FilterChangeKind.New, written: null));

        new JsonGenerateReportRenderer(raw).Render(report, Options);

        JsonElement filter = JsonElementOf(raw.Text).GetProperty("filters")[0];
        filter.GetProperty("written").ValueKind.ShouldBe(JsonValueKind.Null);
        filter.GetProperty("change").GetString().ShouldBe("new");
    }

    private static JsonElement JsonElementOf(string text)
    {
        using var document = JsonDocument.Parse(text);
        return document.RootElement.Clone();
    }
}
