using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using SlnfGen.Cli.Composition;
using Spectre.Console.Cli;
using Xunit;

namespace SlnfGen.Cli.Tests.Composition;

/// <summary>
/// Checks that the command framework's registrar registers each kind of registration into the service collection, so that
/// commands and their settings receive the services the composition root provides.
/// </summary>
public sealed class TypeRegistrarTests
{
    [Fact]
    public void Register_ResolvesTheImplementationForTheService()
    {
        TypeRegistrar registrar = new(new ServiceCollection());
        registrar.Register(typeof(IGreeter), typeof(Greeter));

        ITypeResolver resolver = registrar.Build();

        resolver.Resolve(typeof(IGreeter)).ShouldBeOfType<Greeter>();
    }

    [Fact]
    public void Register_CreatesANewInstanceForEachResolution()
    {
        TypeRegistrar registrar = new(new ServiceCollection());
        registrar.Register(typeof(Greeter), typeof(Greeter));

        ITypeResolver resolver = registrar.Build();

        resolver.Resolve(typeof(Greeter)).ShouldNotBeSameAs(resolver.Resolve(typeof(Greeter)));
    }

    [Fact]
    public void Register_ResolvesDependenciesOfTheImplementation()
    {
        var services = new ServiceCollection();
        services.AddSingleton(new Name(Value: "slnfgen"));
        TypeRegistrar registrar = new(services);
        registrar.Register(typeof(IGreeter), typeof(NamedGreeter));

        ITypeResolver resolver = registrar.Build();

        resolver.Resolve(typeof(IGreeter)).ShouldBeOfType<NamedGreeter>().Greet().ShouldBe("hello slnfgen");
    }

    [Fact]
    public void RegisterInstance_ResolvesTheSameInstance()
    {
        TypeRegistrar registrar = new(new ServiceCollection());
        var greeter = new Greeter();
        registrar.RegisterInstance(typeof(IGreeter), greeter);

        ITypeResolver resolver = registrar.Build();

        resolver.Resolve(typeof(IGreeter)).ShouldBeSameAs(greeter);
    }

    [Fact]
    public void RegisterLazy_CallsTheFactoryWhenTheServiceIsResolved()
    {
        TypeRegistrar registrar = new(new ServiceCollection());
        var factoryCalls = new List<string>();
        registrar.RegisterLazy(typeof(IGreeter), () =>
        {
            factoryCalls.Add("called");
            return new Greeter();
        });

        ITypeResolver resolver = registrar.Build();
        factoryCalls.ShouldBeEmpty();

        resolver.Resolve(typeof(IGreeter));

        factoryCalls.Count.ShouldBe(1);
    }

    [Fact]
    public void Build_WithAMissingDependency_FailsValidationAtStartup()
    {
        TypeRegistrar registrar = new(new ServiceCollection());
        registrar.Register(typeof(NamedGreeter), typeof(NamedGreeter));

        Should.Throw<AggregateException>(() => registrar.Build());
    }

    private interface IGreeter
    {
        string Greet();
    }

    private sealed record Name(string Value);

    private sealed class Greeter : IGreeter
    {
        public string Greet()
        {
            return "hello";
        }
    }

    private sealed class NamedGreeter(Name name) : IGreeter
    {
        public string Greet()
        {
            return "hello " + name.Value;
        }
    }
}
