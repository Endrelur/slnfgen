using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using SlnfGen.Cli.Composition;
using Spectre.Console.Cli;
using Xunit;

namespace SlnfGen.Cli.Tests.Composition;

/// <summary>
/// Checks that the command framework's resolver answers only for registered services and releases the container when the
/// application finishes.
/// </summary>
public sealed class TypeResolverTests
{
    [Fact]
    public void Resolve_OfAnUnregisteredType_ReturnsNull()
    {
        TypeRegistrar registrar = new(new ServiceCollection());

        ITypeResolver resolver = registrar.Build();

        resolver.Resolve(typeof(IDisposable)).ShouldBeNull();
    }

    [Fact]
    public void Resolve_OfNull_ReturnsNull()
    {
        TypeRegistrar registrar = new(new ServiceCollection());

        ITypeResolver resolver = registrar.Build();

        resolver.Resolve(type: null).ShouldBeNull();
    }

    [Fact]
    public void Dispose_DisposesTheSingletonsOfTheContainer()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IDisposable>(_ => new DisposableService());
        TypeRegistrar registrar = new(services);
        ITypeResolver resolver = registrar.Build();
        var disposable = (DisposableService)resolver.Resolve(typeof(IDisposable))!;

        ((IDisposable)resolver).Dispose();

        disposable.IsDisposed.ShouldBeTrue();
    }

    private sealed class DisposableService : IDisposable
    {
        public bool IsDisposed
        {
            get;
            private set;
        }

        public void Dispose()
        {
            IsDisposed = true;
        }
    }
}
