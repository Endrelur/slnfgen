using SlnfGen.Contracts.Doctor;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Tests.Support;

/// <summary>
/// Wires the doctor's ports to substitutes that answer from registered solutions and filter files. The selection is the
/// real implementation, so tests describe doctor behaviour and not the plumbing.
/// </summary>
internal sealed class DoctorTestBench
{
    /// <summary>
    /// Gets the substitutes for the configuration, solution, project and filter ports, shared with the generate tests.
    /// </summary>
    public GenerateTestBench Ports { get; } = new();

    /// <summary>
    /// Gets the environment and file system substitutes, which describe a healthy machine unless a test changes them.
    /// </summary>
    public DoctorProbes Probes { get; } = new();

    /// <summary>
    /// Builds the filter that includes the App project, which the App solution registered by <see cref="AddAppSolution"/>
    /// contains.
    /// </summary>
    /// <returns>The App filter.</returns>
    public static FilterSpec AppFilter()
    {
        return FilterSpecBuilder.Named("App").Include("App").Build();
    }

    /// <summary>
    /// Makes the configuration loader return a configuration with the given filters.
    /// </summary>
    /// <param name="filters">The filters, in configuration order.</param>
    public void UseConfig(params FilterSpec[] filters)
    {
        TestConfig.Use(Ports.ConfigLoader, filters);
    }

    /// <summary>
    /// Makes the configuration loader fail with a configuration error.
    /// </summary>
    /// <param name="code">The category of the failure.</param>
    /// <param name="message">What the loader reports.</param>
    public void FailConfig(ErrorCode code, string message)
    {
        TestConfig.Fail(Ports.ConfigLoader, new Error(Code: code, Message: message, Path: TestConfig.ConfigPath));
    }

    /// <summary>
    /// Registers the App solution, in which the App project references the Lib project.
    /// </summary>
    public void AddAppSolution()
    {
        GenerateScenario.AddAppSolution(Ports);
    }

    /// <summary>
    /// Loads the doctor context for the given filters, as the use case does before it runs the checks.
    /// </summary>
    /// <param name="filters">The filters of the configuration.</param>
    /// <returns>The loaded context.</returns>
    public DoctorContext LoadContext(params FilterSpec[] filters)
    {
        UseConfig(filters);
        return LoadConfiguredContext();
    }

    /// <summary>
    /// Loads the doctor context with whatever the configuration loader is set to answer.
    /// </summary>
    /// <returns>The loaded context.</returns>
    public DoctorContext LoadConfiguredContext()
    {
        return DoctorWiring.LoadContext(Ports, CancellationToken.None);
    }

    /// <summary>
    /// Loads the doctor context for the configured filters after the user has cancelled the run.
    /// </summary>
    /// <returns>The loaded context, which holds no solutions.</returns>
    public DoctorContext LoadContextCancelled()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        return DoctorWiring.LoadContext(Ports, cancellation.Token);
    }

    /// <summary>
    /// Loads the doctor context for the App filter.
    /// </summary>
    /// <returns>The loaded context.</returns>
    public DoctorContext LoadAppContext()
    {
        return LoadContext(AppFilter());
    }

    /// <summary>
    /// Loads the App filter and returns the solution that holds it.
    /// </summary>
    /// <returns>The App solution as loaded.</returns>
    public DoctorSolution LoadAppSolution()
    {
        return LoadAppContext().Solutions.Single();
    }

    /// <summary>
    /// Loads the App filter and returns it as loaded.
    /// </summary>
    /// <returns>The App filter as loaded.</returns>
    public DoctorFilter LoadAppFilter()
    {
        return LoadAppSolution().Filters.Single();
    }
}
