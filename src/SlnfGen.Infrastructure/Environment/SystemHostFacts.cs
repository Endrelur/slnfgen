using System.Runtime.InteropServices;

namespace SlnfGen.Infrastructure.Environment;

/// <summary>
/// Reads the facts of the real process, which is the only place where the runtime and console are queried.
/// </summary>
internal sealed class SystemHostFacts : IHostFacts
{
    /// <summary>
    /// Gets the framework description of the running runtime.
    /// </summary>
    public string RuntimeDescription => RuntimeInformation.FrameworkDescription;

    /// <summary>
    /// Gets whether standard output is redirected.
    /// </summary>
    public bool IsOutputRedirected => Console.IsOutputRedirected;
}
