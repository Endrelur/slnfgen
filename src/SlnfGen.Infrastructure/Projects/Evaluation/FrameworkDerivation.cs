namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Derives the framework identifier and version, as the SDK does just before Directory.Build.targets is imported.
/// </summary>
internal static class FrameworkDerivation
{
    private const string FrameworkProperty = "TargetFramework";
    private const string FrameworksProperty = "TargetFrameworks";
    private const string IdentifierProperty = "TargetFrameworkIdentifier";
    private const string VersionProperty = "TargetFrameworkVersion";

    /// <summary>
    /// Sets the framework identifier and version from the TargetFramework of the project, empty in the outer evaluation of a
    /// multi-target project, or from the first entry of TargetFrameworks when that list cannot be decided. The SDK sets them only
    /// when they are not already set.
    /// </summary>
    /// <param name="properties">The properties of the project at the Directory.Build.targets import.</param>
    public static void Derive(PropertyEnvironment properties)
    {
        if (properties.TryGet(IdentifierProperty, out ValueOutcome current) && current.Text is { Length: > 0 })
        {
            return;
        }

        if (FrameworkDimension.IsCrossTargeting(properties))
        {
            // The outer evaluation of a multi-target project has no framework, so MSBuild derives nothing there; each inner
            // evaluation derives the names from its own framework.
            properties.Assign(IdentifierProperty, ValueOutcome.Known(string.Empty));
            properties.Assign(VersionProperty, ValueOutcome.Known(string.Empty));
            return;
        }

        ValueOutcome framework = FrameworkText(properties);
        if (!framework.IsKnown)
        {
            properties.Assign(IdentifierProperty, ValueOutcome.Unknown(framework.Reason));
            properties.Assign(VersionProperty, ValueOutcome.Unknown(framework.Reason));
            return;
        }

        string text = framework.Text!.Trim();
        if (text.Length == 0)
        {
            Unknown("TargetFramework is not set in the files that are read");
            return;
        }

        if (!TargetFrameworkTable.TryDerive(text, out string identifier, out string version))
        {
            Unknown($"the framework '{text}' is not in the framework table of the evaluator");
            return;
        }

        properties.Assign(IdentifierProperty, ValueOutcome.Known(identifier));
        properties.Assign(VersionProperty, ValueOutcome.Known(version));

        void Unknown(string reason)
        {
            properties.Assign(IdentifierProperty, ValueOutcome.Unknown(reason));
            properties.Assign(VersionProperty, ValueOutcome.Unknown(reason));
        }
    }

    private static ValueOutcome FrameworkText(PropertyEnvironment properties)
    {
        if (!properties.TryGet(FrameworkProperty, out ValueOutcome single))
        {
            single = ValueOutcome.Known(string.Empty);
        }

        if (!single.IsKnown || single.Text!.Trim().Length > 0)
        {
            return single;
        }

        if (properties.TryGet(FrameworksProperty, out ValueOutcome many))
        {
            return many.IsKnown ? ValueOutcome.Known(FirstOf(many.Text!)) : many;
        }

        return single;
    }

    private static string FirstOf(string list)
    {
        foreach (string part in list.Split(';'))
        {
            if (part.Trim().Length > 0)
            {
                return part.Trim();
            }
        }

        return string.Empty;
    }
}
