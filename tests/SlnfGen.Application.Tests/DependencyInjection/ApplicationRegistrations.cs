using Microsoft.Extensions.DependencyInjection;
using SlnfGen.Application.DependencyInjection;

namespace SlnfGen.Application.Tests.DependencyInjection;

/// <summary>
/// Creates a service collection with only the application registered, so that registration tests inspect what the
/// application adds and nothing else.
/// </summary>
internal static class ApplicationRegistrations
{
    /// <summary>
    /// Creates the collection.
    /// </summary>
    /// <returns>The collection holding the application's registrations.</returns>
    public static IServiceCollection Create()
    {
        var services = new ServiceCollection();
        services.AddApplication();
        return services;
    }
}
