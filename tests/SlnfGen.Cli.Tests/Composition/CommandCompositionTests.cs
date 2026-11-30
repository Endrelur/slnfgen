using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using SlnfGen.Cli.Composition;
using SlnfGen.Cli.Tests.Support;
using Spectre.Console;
using Spectre.Console.Cli;

using Xunit;

namespace SlnfGen.Cli.Tests.Composition;

/// <summary>
/// Checks the composition root: that the container builds with validation, that every command resolves from it, and that every
/// service registration is one the registration rule allows.
/// </summary>
public sealed class CommandCompositionTests
{
    [Theory]
    [InlineData("generate")]
    [InlineData("doctor")]
    [InlineData("init")]
    [InlineData("schema")]
    public void EveryCommand_ResolvesFromTheValidatedContainer(string commandName)
    {
        var host = CliTestHost.WithSubstitutes();

        CliRunResult result = host.Run(commandName);

        result.ExitCode.ShouldBe(0);
    }

    [Fact]
    public void RegistrationRule_EveryServiceTypeIsAContractCliInterfaceConsoleOrCommand()
    {
        var services = new ServiceCollection();
        services.AddSlnfGen();
        CommandAppFactory.Create(services);

        IEnumerable<Type> serviceTypes = services.Select(descriptor => descriptor.ServiceType).Distinct();

        foreach (Type serviceType in serviceTypes)
        {
            IsAllowedServiceType(serviceType).ShouldBeTrue(serviceType.FullName);
        }
    }

    private static bool IsAllowedServiceType(Type serviceType)
    {
        if (serviceType == typeof(IAnsiConsole) || typeof(ICommand).IsAssignableFrom(serviceType))
        {
            return true;
        }

        return serviceType.Namespace?.StartsWith("Spectre.Console", StringComparison.Ordinal) == true
            || (serviceType.IsInterface
                && (serviceType.Namespace?.StartsWith("SlnfGen.Contracts", StringComparison.Ordinal) == true
                    || serviceType.Namespace?.StartsWith("SlnfGen.Cli", StringComparison.Ordinal) == true));
    }
}
