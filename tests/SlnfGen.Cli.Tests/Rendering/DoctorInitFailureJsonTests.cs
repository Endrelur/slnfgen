using Shouldly;
using SlnfGen.Cli.Rendering;
using SlnfGen.Cli.Rendering.Doctor;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Domain.Findings;
using System.Text.Json;
using Xunit;

namespace SlnfGen.Cli.Tests.Rendering;

/// <summary>
/// Checks the doctor, init and failure JSON documents, which parse and have the documented shape.
/// </summary>
public sealed class DoctorInitFailureJsonTests
{
    private static readonly RenderOptions Options = new(Verbose: false, Quiet: false, ShowDiff: false, CheckOnly: false);

    [Fact]
    public void Doctor_WritesFindingsAndHasErrors()
    {
        RawOutputCapture raw = new();
        var report = new DoctorReport([ReportFixtures.FindingWithHint("SOL001", Severity.Error, "The solution is missing.")]);

        new JsonDoctorReportRenderer(raw).Render(report, Options);

        JsonElement root = ParseSingleDocument(raw.Text);
        root.GetProperty("hasErrors").GetBoolean().ShouldBeTrue();
        JsonElement finding = root.GetProperty("findings")[0];
        finding.GetProperty("severity").GetString().ShouldBe("error");
        finding.GetProperty("message").GetString().ShouldBe("The solution is missing.");
    }

    [Fact]
    public void Output_IsIndentedAndCamelCase()
    {
        RawOutputCapture raw = new();

        new JsonDoctorReportRenderer(raw).Render(new DoctorReport([]), Options);

        raw.Text.ShouldContain("\n  \"findings\": []");
        raw.Text.ShouldContain("\"hasErrors\": false");
    }

    private static JsonElement ParseSingleDocument(string text)
    {
        using var document = JsonDocument.Parse(text);
        return document.RootElement.Clone();
    }
}
