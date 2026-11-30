using SlnfGen.Contracts.Filters;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Results;

namespace SlnfGen.Contracts.Doctor;

/// <summary>
/// One filter as doctor loaded it: its definition, what its rules select now and what its file on disk lists.
/// </summary>
/// <param name="Spec">The filter as the configuration defines it.</param>
/// <param name="OutputPath">The full path of the filter file that generation writes.</param>
/// <param name="Selection">The projects the rules select, or null when the solution graph is not available.</param>
/// <param name="ExistingFilter">The filter file on disk, or a not-found failure when it does not exist yet.</param>
public sealed record DoctorFilter(
    FilterSpec Spec,
    string OutputPath,
    Result<SelectionResult>? Selection,
    Result<SolutionFilter> ExistingFilter);
