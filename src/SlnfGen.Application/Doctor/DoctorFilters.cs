using SlnfGen.Contracts.Doctor;

namespace SlnfGen.Application.Doctor;

/// <summary>
/// Lists the filters of a loaded context in configuration order, so that every filter check walks the same list.
/// </summary>
internal static class DoctorFilters
{
    /// <summary>
    /// Lists every filter of every solution, in configuration order.
    /// </summary>
    /// <param name="context">The loaded context.</param>
    /// <returns>The filters, each once.</returns>
    public static List<DoctorFilter> AllOf(DoctorContext context)
    {
        List<DoctorFilter> filters = [];
        foreach (DoctorSolution solution in context.Solutions)
        {
            filters.AddRange(solution.Filters);
        }

        return filters;
    }
}
