using SlnfGen.Infrastructure.Environment;

namespace SlnfGen.Infrastructure.Tests.Support;

/// <summary>
/// Stands in for the host's runtime and terminal facts, so that environment checks can be tested on any machine.
/// </summary>
internal sealed class FakeHostFacts(string runtimeDescription = "Fake runtime", bool isOutputRedirected = false)
    : IHostFacts
{
    /// <summary>
    /// Gets the runtime description this fake reports.
    /// </summary>
    public string RuntimeDescription { get; } = runtimeDescription;

    /// <summary>
    /// Gets whether this fake reports standard output as redirected.
    /// </summary>
    public bool IsOutputRedirected { get; } = isOutputRedirected;
}
