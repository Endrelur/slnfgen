using SlnfGen.Contracts.Configuration;
using SlnfGen.Domain.Results;

namespace SlnfGen.Infrastructure.Configuration;

/// <summary>
/// Reads the msbuildSdks object of the configuration: read is off unless it is true, and a package folder, when written, is not blank.
/// </summary>
internal static class ConfigMSBuildSdksMapper
{
    /// <summary>
    /// Maps the object as the document has it.
    /// </summary>
    /// <param name="document">The object.</param>
    /// <param name="configPath">The path of the configuration file, for the error.</param>
    /// <returns>The option, or an error that names the JSON path of a blank folder.</returns>
    public static Result<MSBuildSdksOption> Map(ConfigMSBuildSdksDocument document, string configPath)
    {
        if (document.PackageFolder is { } folder && string.IsNullOrWhiteSpace(folder))
        {
            return ConfigErrors.Invalid<MSBuildSdksOption>(
                "at $.msbuildSdks.packageFolder: the package folder is blank. Name the folder, or leave the key out for the NuGet default (NUGET_PACKAGES, else ~/.nuget/packages).",
                configPath);
        }

        return Result.Success(new MSBuildSdksOption(Read: document.Read ?? false, PackageFolder: document.PackageFolder));
    }
}
