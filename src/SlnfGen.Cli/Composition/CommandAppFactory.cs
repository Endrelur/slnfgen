using Microsoft.Extensions.DependencyInjection;
using SlnfGen.Cli.Commands.Doctor;
using SlnfGen.Cli.Commands.Generate;
using SlnfGen.Cli.Commands.Init;
using SlnfGen.Cli.Commands.Schema;
using SlnfGen.Cli.Commands.Update;
using Spectre.Console.Cli;

namespace SlnfGen.Cli.Composition;

/// <summary>
/// Builds the command application: the commands with their descriptions and examples, the exception handler, and the
/// container that creates the commands. The program and the tests use this one factory.
/// </summary>
internal static class CommandAppFactory
{
    private const string ApplicationName = "slnfgen";

    /// <summary>
    /// Creates the command application over a service collection that already holds the registrations.
    /// </summary>
    /// <param name="services">The collection that holds every registration of the application.</param>
    /// <returns>The application, ready to run.</returns>
    public static CommandApp Create(IServiceCollection services)
    {
        var app = new CommandApp(new TypeRegistrar(services));
        app.Configure(ConfigureApplication);
        return app;
    }

    /// <summary>
    /// Describes the commands, their examples, the application name and version, the strict parsing that rejects unknown
    /// options, and the exception handler.
    /// </summary>
    /// <param name="configurator">The configurator of the application.</param>
    internal static void ConfigureApplication(IConfigurator configurator)
    {
        configurator.SetApplicationName(ApplicationName);
        configurator.SetApplicationVersion(ApplicationVersion.Text);
        configurator.ValidateExamples();
        configurator.UseStrictParsing();
        configurator.SetExceptionHandler((exception, resolver) =>
            AppExceptionHandler.Handle(exception, resolver, configurator.Settings.Console));
        AddCommands(configurator);
    }

    private static void AddCommands(IConfigurator configurator)
    {
        configurator.AddCommand<GenerateCommand>("generate")
            .WithExample("generate")
            .WithExample("generate", "configs/backend.json", "--diff", "--dry-run")
            .WithExample("generate", "--check")
            .WithExample("generate", "--parallel", "4");
        configurator.AddCommand<DoctorCommand>("doctor")
            .WithExample("doctor")
            .WithExample("doctor", "--format", "json");
        configurator.AddCommand<UpdateCommand>("update")
            .WithExample("update")
            .WithExample("update", "--check")
            .WithExample("update", "--version", "0.1.0");
        configurator.AddCommand<InitCommand>("init")
            .WithExample("init")
            .WithExample("init", "my-config.json", "--solution", "App.slnx");
        configurator.AddCommand<SchemaCommand>("schema")
            .WithExample("schema");
    }
}
