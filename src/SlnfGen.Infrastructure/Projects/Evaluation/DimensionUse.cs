namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The dimensions that the slice of a project reads, so that the project is evaluated for their values. A dimension that the
/// configuration fixes is not read: its value is the configured one. A dimension that no statement on the slice reads is not
/// enumerated, so a project that reads none is evaluated once, as in 0.2.0.
/// </summary>
/// <param name="Configuration">True when the slice reads Configuration, which is then enumerated.</param>
/// <param name="Platform">True when the slice reads Platform, which is then enumerated.</param>
/// <param name="Framework">True when the slice reads the target framework or a name derived from it.</param>
/// <param name="OperatingSystem">True when the slice reads $(OS) or calls an operating-system function, and the configuration does not fix the system.</param>
internal readonly record struct DimensionUse(bool Configuration, bool Platform, bool Framework, bool OperatingSystem)
{
    /// <summary>
    /// Gets whether the slice reads any dimension.
    /// </summary>
    public bool Any => Configuration || Platform || Framework || OperatingSystem;

    /// <summary>
    /// Decides which dimensions the slice reads, from the relevant names of the slice.
    /// </summary>
    /// <param name="names">The relevant names of the project, computed with the configured names as the only global names.</param>
    /// <param name="configured">The properties that the configuration sets.</param>
    /// <returns>The dimensions that the slice reads.</returns>
    public static DimensionUse Of(RelevantNames names, IReadOnlyDictionary<string, string> configured)
    {
        return new DimensionUse(
            Configuration: IsRead(names, configured, DimensionValues.ConfigurationProperty),
            Platform: IsRead(names, configured, DimensionValues.PlatformProperty),
            Framework: FrameworkDimension.IsRead(names, configured),
            OperatingSystem: (names.Contains(OperatingSystems.ReadName) || names.Contains(OperatingSystems.FunctionReadName))
                && DimensionValues.SystemsOf(configured).Count > 1);
    }

    /// <summary>
    /// Tells whether an evaluation of a scope must record the marked texts of the values that read an undefined property, which
    /// the enumeration of the dimension lists needs.
    /// </summary>
    /// <param name="scope">The scope of the pass.</param>
    /// <param name="configured">The properties that the configuration sets.</param>
    /// <returns>True when the scope reads a dimension.</returns>
    public static bool KeepsMarks(ProjectScope scope, IReadOnlyDictionary<string, string> configured)
    {
        return Of(scope.Names, configured).Any;
    }

    /// <summary>
    /// Gets the names of the dimensions that the slice reads, in the fixed order, for the message of the evaluation limit.
    /// </summary>
    /// <returns>The names, separated by commas.</returns>
    public string Describe()
    {
        List<string> names = [];
        if (Configuration)
        {
            names.Add(nameof(EvaluationDimension.Configuration));
        }

        if (Platform)
        {
            names.Add(nameof(EvaluationDimension.Platform));
        }

        if (Framework)
        {
            names.Add(nameof(EvaluationDimension.TargetFramework));
        }

        if (OperatingSystem)
        {
            names.Add(nameof(EvaluationDimension.OperatingSystem));
        }

        return string.Join(", ", names);
    }

    private static bool IsRead(RelevantNames names, IReadOnlyDictionary<string, string> configured, string property)
    {
        return !configured.ContainsKey(property) && names.Contains(property);
    }
}
