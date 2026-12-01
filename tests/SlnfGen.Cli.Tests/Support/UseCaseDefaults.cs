using SlnfGen.Contracts.Init;

namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Supplies the results the use case substitutes return until a test sets its own, so that each test starts from the
/// same successful state.
/// </summary>
internal static class UseCaseDefaults
{
    /// <summary>
    /// Creates the init result that a successful init returns by default.
    /// </summary>
    /// <returns>The init result.</returns>
    public static InitResult Init()
    {
        return new InitResult(ConfigPath: "/work/slnfgen.json", SolutionPath: "/work/App.slnx");
    }

    /// <summary>
    /// Creates the schema text that the schema provider returns by default.
    /// </summary>
    /// <returns>The schema text, ending with a line feed.</returns>
    public static string Schema()
    {
        return "{ \"type\": \"object\" }\n";
    }
}
