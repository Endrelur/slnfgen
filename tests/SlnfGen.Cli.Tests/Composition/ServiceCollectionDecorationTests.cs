using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using SlnfGen.Cli.Composition;
using Xunit;

namespace SlnfGen.Cli.Tests.Composition;

/// <summary>
/// Checks that the decoration helper wraps the registration that serves a service and keeps its lifetime, so that
/// decorators can be added to the composition root without changing the code that registered the service.
/// </summary>
public sealed class ServiceCollectionDecorationTests
{
    [Fact]
    public void Decorate_WrapsTheLastRegistrationOfTheService()
    {
        var services = new ServiceCollection();
        services.AddTransient<IGreeter, EnglishGreeter>();
        services.AddTransient<IGreeter, FrenchGreeter>();

        services.Decorate<IGreeter, LoudGreeter>();

        using ServiceProvider provider = services.BuildServiceProvider();
        provider.GetRequiredService<IGreeter>().Greet().ShouldBe("LOUD bonjour");
    }

    [Fact]
    public void Decorate_KeepsTheRegistrationOrderOfOtherServices()
    {
        var services = new ServiceCollection();
        services.AddTransient<IGreeter, EnglishGreeter>();
        services.AddTransient<IGreeter, FrenchGreeter>();

        services.Decorate<IGreeter, LoudGreeter>();

        services.Count.ShouldBe(2);
        services[0].ImplementationType.ShouldBe(typeof(EnglishGreeter));
    }

    [Fact]
    public void Decorate_ReturnsTheSameCollection()
    {
        var services = new ServiceCollection();
        services.AddTransient<IGreeter, EnglishGreeter>();

        IServiceCollection returned = services.Decorate<IGreeter, LoudGreeter>();

        returned.ShouldBeSameAs(services);
    }

    [Fact]
    public void Decorate_WithoutARegistration_LeavesTheCollectionUnchanged()
    {
        var services = new ServiceCollection();
        services.AddTransient<IFarewell, PoliteFarewell>();

        services.Decorate<IGreeter, LoudGreeter>();

        services.Count.ShouldBe(1);
        services[0].ServiceType.ShouldBe(typeof(IFarewell));
        services[0].ImplementationType.ShouldBe(typeof(PoliteFarewell));
    }

    [Fact]
    public void Decorate_WithoutARegistration_ReturnsTheCollectionAndBuildsWithoutError()
    {
        var services = new ServiceCollection();

        IServiceCollection returned = services.Decorate<IGreeter, LoudGreeter>();

        returned.ShouldBeSameAs(services);
        services.Count.ShouldBe(0);
    }

    [Fact]
    public void Decorate_PreservesATransientLifetime()
    {
        var services = new ServiceCollection();
        services.AddTransient<IGreeter, EnglishGreeter>();

        services.Decorate<IGreeter, LoudGreeter>();

        services[0].Lifetime.ShouldBe(ServiceLifetime.Transient);
    }

    [Fact]
    public void Decorate_PreservesASingletonLifetime()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IGreeter, EnglishGreeter>();

        services.Decorate<IGreeter, LoudGreeter>();

        services[0].Lifetime.ShouldBe(ServiceLifetime.Singleton);
    }

    [Fact]
    public void Decorate_OfASingleton_ResolvesTheSameDecoratorEveryTime()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IGreeter, EnglishGreeter>();
        services.Decorate<IGreeter, LoudGreeter>();

        using ServiceProvider provider = services.BuildServiceProvider();

        provider.GetRequiredService<IGreeter>().ShouldBeSameAs(provider.GetRequiredService<IGreeter>());
    }

    [Fact]
    public void Decorate_OfATransient_ResolvesANewDecoratorEveryTime()
    {
        var services = new ServiceCollection();
        services.AddTransient<IGreeter, EnglishGreeter>();
        services.Decorate<IGreeter, LoudGreeter>();

        using ServiceProvider provider = services.BuildServiceProvider();

        provider.GetRequiredService<IGreeter>().ShouldNotBeSameAs(provider.GetRequiredService<IGreeter>());
    }

    [Fact]
    public void Decorate_OfAnInstanceRegistration_WrapsThatInstance()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IGreeter>(new EnglishGreeter());
        services.Decorate<IGreeter, LoudGreeter>();

        using ServiceProvider provider = services.BuildServiceProvider();

        provider.GetRequiredService<IGreeter>().Greet().ShouldBe("LOUD hello");
    }

    [Fact]
    public void Decorate_OfAFactoryRegistration_WrapsTheFactoryResult()
    {
        var services = new ServiceCollection();
        services.AddTransient<IGreeter>(provider => new FrenchGreeter());
        services.Decorate<IGreeter, LoudGreeter>();

        using ServiceProvider provider = services.BuildServiceProvider();

        provider.GetRequiredService<IGreeter>().Greet().ShouldBe("LOUD bonjour");
    }

    [Fact]
    public void Decorate_ResolvesOtherDependenciesOfTheDecoratorThroughTheContainer()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IGreetingStyle, ShoutingStyle>();
        services.AddTransient<IGreeter, EnglishGreeter>();
        services.Decorate<IGreeter, StyledGreeter>();

        using ServiceProvider provider = services.BuildServiceProvider();

        provider.GetRequiredService<IGreeter>().Greet().ShouldBe("HELLO!");
    }

    [Fact]
    public void Decorate_PassesValidationWhenBuiltWithValidationOn()
    {
        var services = new ServiceCollection();
        services.AddTransient<IGreeter, EnglishGreeter>();
        services.AddSingleton<IGreetingStyle, ShoutingStyle>();
        services.Decorate<IGreeter, StyledGreeter>();
        var options = new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true };

        using ServiceProvider provider = services.BuildServiceProvider(options);

        provider.GetRequiredService<IGreeter>().ShouldNotBeNull();
    }

    private interface IGreeter
    {
        string Greet();
    }

    private interface IFarewell
    {
        string Bye();
    }

    private interface IGreetingStyle
    {
        string Format(string text);
    }

    private sealed class EnglishGreeter : IGreeter
    {
        public string Greet()
        {
            return "hello";
        }
    }

    private sealed class FrenchGreeter : IGreeter
    {
        public string Greet()
        {
            return "bonjour";
        }
    }

    private sealed class PoliteFarewell : IFarewell
    {
        public string Bye()
        {
            return "goodbye";
        }
    }

    private sealed class ShoutingStyle : IGreetingStyle
    {
        public string Format(string text)
        {
            return text.ToUpperInvariant() + "!";
        }
    }

    private sealed class LoudGreeter(IGreeter inner) : IGreeter
    {
        public string Greet()
        {
            return "LOUD " + inner.Greet();
        }
    }

    private sealed class StyledGreeter(IGreeter inner, IGreetingStyle style) : IGreeter
    {
        public string Greet()
        {
            return style.Format(inner.Greet());
        }
    }
}
