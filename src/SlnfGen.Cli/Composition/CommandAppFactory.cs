using Spectre.Console.Cli;

namespace SlnfGen.Cli.Composition;

/// <summary>
/// Describes the slnfgen application to the command framework, shared by the program and the tests.
/// </summary>
internal static class CommandAppFactory
{
    private const string ApplicationName = "slnfgen";

    internal static void ConfigureApplication(IConfigurator configurator)
    {
        configurator.SetApplicationName(ApplicationName);
        configurator.SetApplicationVersion(ReadVersionText());
    }

    private static string ReadVersionText()
    {
        Version? assemblyVersion = typeof(CommandAppFactory).Assembly.GetName().Version;
        return assemblyVersion?.ToString(3) ?? "unknown";
    }
}
