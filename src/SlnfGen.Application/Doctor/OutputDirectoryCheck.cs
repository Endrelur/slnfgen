using SlnfGen.Contracts.Doctor;
using SlnfGen.Contracts.FileSystem;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Application.Doctor;

/// <summary>
/// Reports whether the folder that each filter writes to can be written to. A folder that does not exist yet is judged
/// by its nearest existing parent, because generation creates it. A regular file on the way makes the folder unwritable.
/// </summary>
internal sealed class OutputDirectoryCheck(IFileSystemProbe fileSystem) : IDoctorCheck
{
    private const string FindingId = "DOC042";

    /// <summary>
    /// Checks the output folder of every filter, once per folder.
    /// </summary>
    /// <param name="context">The loaded context, whose filters name the output folders.</param>
    /// <returns>One informational finding per writable folder and one error per folder that cannot be written
    /// to.</returns>
    public IReadOnlyList<Finding> Run(DoctorContext context)
    {
        List<Finding> findings = [];
        foreach (ProjectPath directory in OutputDirectories(context))
        {
            findings.Add(CheckDirectory(directory));
        }

        return findings;
    }

    private static List<ProjectPath> OutputDirectories(DoctorContext context)
    {
        return context.AllFilters
            .Select(filter => ProjectPath.From(filter.OutputPath).Directory)
            .Distinct()
            .ToList();
    }

    private Finding CheckDirectory(ProjectPath directory)
    {
        ProjectPath nearestExisting = NearestExistingEntry(directory);

        // A regular file where the folder should be cannot hold the filter files, whatever its parent allows.
        if (IsRegularFile(nearestExisting))
        {
            return NotWritable(directory);
        }

        if (fileSystem.CanWriteToDirectory(nearestExisting.Value))
        {
            return Writable(directory);
        }

        return NotWritable(directory);
    }

    private ProjectPath NearestExistingEntry(ProjectPath directory)
    {
        ProjectPath candidate = directory;
        while (!fileSystem.DirectoryExists(candidate.Value) && !fileSystem.FileExists(candidate.Value))
        {
            ProjectPath parent = candidate.Directory;
            if (parent.Equals(candidate))
            {
                return candidate;
            }

            candidate = parent;
        }

        return candidate;
    }

    private bool IsRegularFile(ProjectPath entry)
    {
        return !fileSystem.DirectoryExists(entry.Value) && fileSystem.FileExists(entry.Value);
    }

    private static Finding Writable(ProjectPath directory)
    {
        return new Finding(
            Id: FindingId,
            Severity: Severity.Info,
            Message: $"Output directory '{directory}' can be written to.");
    }

    private static Finding NotWritable(ProjectPath directory)
    {
        return new Finding(
            Id: FindingId,
            Severity: Severity.Error,
            Message: $"Output directory '{directory}' cannot be written to.",
            Hint: "Choose another output directory in the configuration, or fix the permissions of this folder.");
    }
}
