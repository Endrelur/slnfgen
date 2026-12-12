using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Projects.Evaluation;

namespace SlnfGen.Infrastructure.Configuration;

/// <summary>
/// Reads the operatingSystems list of the configuration: each name is windows, linux or osx in any case, and the list is not empty.
/// The caller keeps an absent key as null, which evaluates all three operating systems.
/// </summary>
internal static class ConfigOperatingSystemsMapper
{
    /// <summary>
    /// Maps the names of the configuration to the operating systems, in the order given, without repeats.
    /// </summary>
    /// <param name="names">The names as the document has them.</param>
    /// <param name="configPath">The path of the configuration file, for the error.</param>
    /// <returns>The operating systems, or an error that names the JSON path of the first wrong name.</returns>
    public static Result<IReadOnlyList<string>> Map(List<string?> names, string configPath)
    {
        if (names.Count == 0)
        {
            return ConfigErrors.Invalid<IReadOnlyList<string>>(
                "'operatingSystems' names no operating system. Name one or more of windows, linux and osx, or leave the key out to evaluate all three.",
                configPath);
        }

        List<string> systems = [];
        for (int index = 0; index < names.Count; index++)
        {
            if (names[index] is not { } written)
            {
                return ConfigErrors.Invalid<IReadOnlyList<string>>(
                    $"at $.operatingSystems[{index}]: null is not an operating system. Use windows, linux or osx.",
                    configPath);
            }

            string name = written.Trim();
            string? system = OperatingSystems.All.FirstOrDefault(known => string.Equals(known, name, StringComparison.OrdinalIgnoreCase));
            if (system is null)
            {
                return ConfigErrors.Invalid<IReadOnlyList<string>>(
                    $"at $.operatingSystems[{index}]: '{names[index]}' is not an operating system. Use windows, linux or osx.",
                    configPath);
            }

            if (!systems.Contains(system))
            {
                systems.Add(system);
            }
        }

        return Result.Success<IReadOnlyList<string>>(systems);
    }
}
