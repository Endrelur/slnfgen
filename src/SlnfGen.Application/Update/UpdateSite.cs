using SlnfGen.Contracts.Install;
using SlnfGen.Domain.Releases;

namespace SlnfGen.Application.Update;

/// <summary>
/// Where the running slnfgen lives and which platform it runs on, found before any network call.
/// </summary>
/// <param name="Executable">The executable that is running and its folder.</param>
/// <param name="Platform">The release platform of this machine.</param>
internal sealed record UpdateSite(InstalledExecutable Executable, ReleasePlatform Platform);
