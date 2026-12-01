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
        if (name.StartsWith(ThisFilePrefix, Comparison))
        {
            return ThisFileValue(name[ThisFilePrefix.Length..], file, out value);
        }

        if (name.StartsWith(ProjectPrefix, Comparison))
        {
            return ProjectValue(name[ProjectPrefix.Length..], project, out value);
        }

        value = string.Empty;
        return false;
    }

    private static bool ThisFileValue(string suffix, SourceFile file, out string value)
    {
        if (suffix.Equals("Directory", Comparison))
        {
            value = file.Directory + "/";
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
            value = Path.GetFileNameWithoutExtension(file.FileName);
        }
        else if (suffix.Equals("Extension", Comparison))
        {
            value = Path.GetExtension(file.FileName);
        }
        else
        {
            value = string.Empty;
            return false;
        }

        return true;
    }

    private static bool ProjectValue(string suffix, SourceFile project, out string value)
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
            value = Path.GetFileNameWithoutExtension(project.FileName);
        }
        else if (suffix.Equals("Extension", Comparison))
        {
            value = Path.GetExtension(project.FileName);
        }
        else
        {
            value = string.Empty;
            return false;
        }

        return true;
    }
}
