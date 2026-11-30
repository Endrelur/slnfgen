using Shouldly;
using SlnfGen.Cli.Rendering;
using SlnfGen.Cli.Rendering.Failure;
using SlnfGen.Cli.Rendering.Init;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.Contracts.Init;
using SlnfGen.Domain.Results;
using System.Text.Json;
using Xunit;

namespace SlnfGen.Cli.Tests.Rendering;

/// <summary>
/// Checks the init and failure JSON documents, which parse and have the documented shape.
/// </summary>
public sealed class InitAndFailureJsonTests
{
    private static readonly RenderOptions Options = new(Verbose: false, Quiet: false, ShowDiff: false, CheckOnly: false);

    [Fact]
    public void Init_WritesTheCreatedPaths()
    {
        RawOutputCapture raw = new();

        new JsonInitReportRenderer(raw).Render(new InitResult("/work/slnfgen.json", "/work/App.slnx"), Options);

        JsonElement root = ParseSingleDocument(raw.Text);
        root.GetProperty("configPath").GetString().ShouldBe("/work/slnfgen.json");
        root.GetProperty("solutionPath").GetString().ShouldBe("/work/App.slnx");
    }

    [Fact]
    public void Failure_WritesTheErrorUnderOneKey()
    {
        RawOutputCapture raw = new();
        var error = new Error(ErrorCode.ConfigNotFound, "Config file 'slnfgen.json' does not exist.", "slnfgen.json");

        new JsonFailureRenderer(raw).Render(error);

        JsonElement failure = ParseSingleDocument(raw.Text).GetProperty("error");
        failure.GetProperty("code").GetString().ShouldBe("confignotfound");
        failure.GetProperty("message").GetString().ShouldBe("Config file 'slnfgen.json' does not exist.");
        failure.GetProperty("path").GetString().ShouldBe("slnfgen.json");
    }

    private static JsonElement ParseSingleDocument(string text)
    {
        using var document = JsonDocument.Parse(text);
        return document.RootElement.Clone();
    }
}
