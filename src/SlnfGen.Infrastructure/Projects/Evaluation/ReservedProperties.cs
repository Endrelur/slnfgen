namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Gives the value of the reserved properties that MSBuild defines for every file and every project: the MSBuildThisFile
/// family, which follows the file that holds the expression, and the MSBuildProject family, which follows the project.
/// </summary>
internal static class ReservedProperties
{
    private const string ThisFilePrefix = "MSBuildThisFile";
    private const string ProjectPrefix = "MSBuildProject";
    private const StringComparison Comparison = StringComparison.OrdinalIgnoreCase;

    // Only the name decides whether a property is reserved, so any file answers the question.
    private static readonly SourceFile ProbeFile = new(FullPath: "/p.proj", Directory: "/", FileName: "p.proj");

    /// <summary>
    /// Gets the value of a reserved property.
    /// </summary>
    /// <param name="name">The property name, without case sensitivity.</param>
    /// <param name="file">The file that holds the expression.</param>
    /// <param name="project">The project being evaluated.</param>
    /// <param name="value">The value when the name is reserved.</param>
    /// <returns>True when the name is one of the reserved properties.</returns>
    public static bool TryValueOf(string name, SourceFile file, SourceFile project, out string value)
    {
        if (name.AsSpan().StartsWith(ThisFilePrefix, Comparison))
        {
            return ThisFileValue(name.AsSpan(ThisFilePrefix.Length), file, out value);
        }

        if (name.AsSpan().StartsWith(ProjectPrefix, Comparison))
        {
            return ProjectValue(name.AsSpan(ProjectPrefix.Length), project, out value);
        }

        value = string.Empty;
        return false;
    }

    /// <summary>
    /// Tells whether a name is a reserved property, which no file can define.
    /// </summary>
    /// <param name="name">The property name, without case sensitivity.</param>
    /// <returns>True for a name of the MSBuildThisFile or MSBuildProject family that has a value.</returns>
    public static bool IsReserved(string name)
    {
        return IsOfThisFile(name) || IsOfProject(name);
    }

    /// <summary>
    /// Tells whether a name is a reserved property of the file that holds the expression, which is the same for every project.
    /// </summary>
    /// <param name="name">The property name, without case sensitivity.</param>
    /// <returns>True for a name of the MSBuildThisFile family that has a value.</returns>
    public static bool IsOfThisFile(string name)
    {
        return name.AsSpan().StartsWith(ThisFilePrefix, Comparison)
            && ThisFileValue(name.AsSpan(ThisFilePrefix.Length), ProbeFile, out _);
    }

    /// <summary>
    /// Tells whether a name is a reserved property of the project, which differs from project to project.
    /// </summary>
    /// <param name="name">The property name, without case sensitivity.</param>
    /// <returns>True for a name of the MSBuildProject family that has a value.</returns>
    public static bool IsOfProject(string name)
    {
        return name.AsSpan().StartsWith(ProjectPrefix, Comparison)
            && ProjectValue(name.AsSpan(ProjectPrefix.Length), ProbeFile, out _);
    }

    private static bool ThisFileValue(ReadOnlySpan<char> suffix, SourceFile file, out string value)
    {
        if (suffix.Equals("Directory", Comparison))
        {
            value = file.DirectoryWithSlash;
        }
        else if (suffix.Equals("FullPath", Comparison))
        {
            value = file.FullPath;
        }
        else if (suffix.Length == 0)
        {
            value = file.FileName;
        }
        else if (suffix.Equals("FileName", Comparison))
        {
            value = file.FileNameWithoutExtension;
        }
        else if (suffix.Equals("Extension", Comparison))
        {
            value = file.Extension;
        }
        else
        {
            value = string.Empty;
            return false;
        }

        return true;
    }

    private static bool ProjectValue(ReadOnlySpan<char> suffix, SourceFile project, out string value)
    {
        if (suffix.Equals("Directory", Comparison))
        {
            value = project.Directory;
        }
        else if (suffix.Equals("FullPath", Comparison))
        {
            value = project.FullPath;
        }
        else if (suffix.Equals("File", Comparison))
        {
            value = project.FileName;
        }
        else if (suffix.Equals("Name", Comparison))
        {
            value = project.FileNameWithoutExtension;
        }
        else if (suffix.Equals("Extension", Comparison))
        {
            value = project.Extension;
        }
        else
        {
            value = string.Empty;
            return false;
        }

        return true;
    }
}
