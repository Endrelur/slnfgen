using Shouldly;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Configuration;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Configuration;

/// <summary>
/// Checks that the config writer refuses to overwrite a file and fails with the right code when the target is unusable.
/// </summary>
public sealed class JsonConfigWriterFailureTests : IDisposable
{
    private readonly TempDirectory directory = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        directory.Dispose();
    }

    [Fact]
    public void Write_ExistingFile_FailsWithInvalidArgumentAndKeepsTheFile()
    {
        string configPath = directory.WriteText("slnfgen.json", "{ \"keep\": true }");

        Error error = ResultAssertions.ErrorOf(new JsonConfigWriter().Write(configPath, Rich(), includeSchemaReference: true));

        error.Code.ShouldBe(ErrorCode.InvalidArgument);
        error.Path.ShouldBe(configPath);
        File.ReadAllText(configPath).ShouldBe("{ \"keep\": true }");
    }

    [Fact]
    public void Write_TargetIsADirectory_FailsWithOutputWriteFailed()
    {
        string configPath = directory.PathOf("slnfgen.json");
        Directory.CreateDirectory(configPath);

        Error error = ResultAssertions.ErrorOf(new JsonConfigWriter().Write(configPath, Rich(), includeSchemaReference: false));

        error.Code.ShouldBe(ErrorCode.OutputWriteFailed);
        error.Path.ShouldBe(configPath);
    }

    private SlnfGenConfig Rich()
    {
        return ConfigFixtures.Rich(directory.FullPath);
    }
}
