using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The shared fact of one site that reads an undefined property, with the small number that the run gave the site when it
/// first met it, so that a project lists each site once by setting a bit rather than by hashing the fact.
/// </summary>
/// <param name="Id">The number of the site in the run, from 0.</param>
/// <param name="Fact">The fact of the site.</param>
internal sealed record SiteFact(int Id, ReferenceFact Fact);
