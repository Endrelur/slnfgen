using SlnfGen.Cli.Composition;
using SlnfGen.Cli.Host;
using SlnfGen.Contracts.Configuration;
using Spectre.Console.Cli;
using System.ComponentModel;

namespace SlnfGen.Cli.Commands.Schema;

/// <summary>
/// Prints the JSON Schema of the configuration file, so that editors can check a configuration as it is written.
/// </summary>
[Description("Prints the JSON Schema of the configuration file to standard output.")]
internal sealed class SchemaCommand(IConfigSchemaProvider schemaProvider, IRawOutput rawOutput)
    : Command<EmptyCommandSettings>
{
    /// <summary>
    /// Writes the schema text to standard output, unchanged.
    /// </summary>
    /// <param name="context">The command context from the framework.</param>
    /// <param name="settings">Unused: the command takes no options.</param>
    /// <param name="cancellationToken">Unused: the schema is written in one step.</param>
    /// <returns>The success exit code.</returns>
    public override int Execute(CommandContext context, EmptyCommandSettings settings, CancellationToken cancellationToken)
    {
        rawOutput.Write(schemaProvider.GetSchemaJson());
        return ExitCodes.Success;
    }
}
