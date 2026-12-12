using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;
using System.IO.Enumeration;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Walks the folders under the literal part of a wildcard pattern and keeps the files whose full path matches the pattern and
/// none of its excludes. The walk enters only the folders whose names the pattern can still match, lists the files of a folder
/// only where the pattern can end, and stops at the depth that the pattern can reach, unless the pattern has <c>**</c>.
/// </summary>
/// <param name="pattern">The segments of the pattern.</param>
/// <param name="literal">The number of segments of the literal part, which make the root of the walk.</param>
/// <param name="excludes">The segments of each exclude pattern.</param>
/// <param name="maxMatches">The number of files above which the walk stops and the match is capped.</param>
/// <param name="maxDepth">The number of folders below the literal part that the walk enters.</param>
/// <param name="budget">The bounds on the folders and entries that one walk reads; past one, the walk stops and adds no file.</param>
internal sealed class WildcardWalk(
    IReadOnlyList<string> pattern,
    int literal,
    IReadOnlyList<IReadOnlyList<string>> excludes,
    int maxMatches,
    int maxDepth,
    WalkBudget budget)
{
    private const string FolderDescription = "Folder";
    private const string UnreadableReason = "reaches a folder that cannot be read, such as a path that is too long";

    // Every entry is listed, so that each one is counted; the attributes that the walk skips are tested by hand.
    private static readonly EnumerationOptions EntryOptions = new()
    {
        IgnoreInaccessible = true,
        RecurseSubdirectories = false,
        ReturnSpecialDirectories = false,
        AttributesToSkip = default,
    };

    private readonly List<string> found = [];
    private bool capped;
    private int links;
    private int visited;
    private int read;
    private string? stopReason;

    /// <summary>
    /// Walks the folder and returns what it matched.
    /// </summary>
    /// <param name="root">The literal part of the pattern as a folder.</param>
    /// <returns>The matches, sorted, or a capped result.</returns>
    public WildcardMatches Run(string root)
    {
        read = 1;
        Walk(root, depth: 0, Closed([literal]));
        if (stopReason is not null)
        {
            return new WildcardMatches([], Capped: false, StopReason: stopReason, Entries: read);
        }

        if (capped)
        {
            return new WildcardMatches([], Capped: true, Entries: read);
        }

        found.Sort(StringComparer.Ordinal);
        return new WildcardMatches(found, Capped: false, Links: links, Entries: read);
    }

    private bool Walk(string directory, int depth, List<int> states)
    {
        stopReason = ReasonToStop(depth);
        if (stopReason is not null)
        {
            return false;
        }

        // A path that is too long, or a folder that went away, ends the walk: what it matched so far may be only part.
        var failure = new BoundaryFailure(ErrorCode.ProjectUnreadable, directory, FolderDescription);
        Result<bool> walked = BoundaryGuard.Run(failure, () => WalkFolder(directory, depth, states));
        if (walked.TryGetValue(out bool completed))
        {
            return completed;
        }

        stopReason ??= UnreadableReason;
        return false;
    }

    private string? ReasonToStop(int depth)
    {
        if (depth > budget.MaxDepth)
        {
            return budget.DepthReason;
        }

        visited++;
        return visited > budget.MaxDirectories ? budget.DirectoriesReason : null;
    }

    private bool WalkFolder(string directory, int depth, List<int> states)
    {
        bool wantsFiles = states.Contains(pattern.Count - 1);
        bool wantsFolders = depth < maxDepth && states.Exists(state => state < pattern.Count - 1 || GlobPattern.IsAnyFolders(pattern[state]));
        if (!wantsFiles && !wantsFolders)
        {
            return true;
        }

        List<string> subfolders = [];
        if (!ReadFolder(directory, states, wantsFiles, wantsFolders, subfolders))
        {
            return false;
        }

        foreach (string name in subfolders)
        {
            List<int> next = Entered(states, name);
            if (next.Count > 0 && !Walk(JoinPath(directory, name), depth + 1, next))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Lists one folder: adds its matching files and collects the subfolders that the walk may enter.
    /// </summary>
    private bool ReadFolder(string directory, List<int> states, bool wantsFiles, bool wantsFolders, List<string> subfolders)
    {
        // The files are listed with their attributes, so that a matching symbolic link is counted and not read; a link is never
        // followed, so a link loop cannot make the walk go on. Only the entries the walk may use are kept, and every entry is
        // counted, so a folder of many files costs its listing and nothing more.
        var entries = new FileSystemEnumerable<WalkEntry>(
            directory,
            (ref entry) => new WalkEntry(entry.FileName.ToString(), entry.IsDirectory, entry.Attributes.HasFlag(FileAttributes.ReparsePoint)),
            EntryOptions)
        {
            ShouldIncludePredicate = (ref entry) => Keeps(ref entry, states, wantsFiles, wantsFolders),
        };
        foreach (WalkEntry entry in entries)
        {
            if (read > budget.MaxEntries)
            {
                stopReason = budget.EntriesReason;
                return false;
            }

            if (entry.IsDirectory)
            {
                subfolders.Add(entry.Name);
            }
            else if (!AddFile(JoinPath(directory, entry.Name), entry.IsLink))
            {
                return false;
            }
        }

        return true;
    }

    private bool Keeps(ref FileSystemEntry entry, List<int> states, bool wantsFiles, bool wantsFolders)
    {
        read++;
        if (read > budget.MaxEntries)
        {
            return true;
        }

        if (entry.IsDirectory)
        {
            return wantsFolders && !entry.Attributes.HasFlag(FileAttributes.ReparsePoint);
        }

        if (!wantsFiles || !FileNameMatches(states, entry.FileName))
        {
            return false;
        }

        // A hidden or system file is not matched, as the listing of files of .NET skips them by default.
        FileAttributes attributes = entry.Attributes;
        return !attributes.HasFlag(FileAttributes.Hidden) && !attributes.HasFlag(FileAttributes.System);
    }

    private bool FileNameMatches(List<int> states, ReadOnlySpan<char> name)
    {
        int last = pattern.Count - 1;
        return states.Contains(last) && (GlobPattern.IsAnyFolders(pattern[last]) || GlobPattern.NameMatches(pattern[last], name));
    }

    private bool AddFile(string path, bool isLink)
    {
        if (!IsMatch(path))
        {
            return true;
        }

        if (isLink)
        {
            links++;
            return true;
        }

        if (found.Count == maxMatches)
        {
            capped = true;
            return false;
        }

        found.Add(path);
        return true;
    }

    /// <summary>
    /// Gets the places in the pattern that a folder name leads to from the places reached in its parent: a <c>**</c> takes the
    /// name and stays, any other segment before the last takes a name that it matches.
    /// </summary>
    private List<int> Entered(List<int> states, string name)
    {
        List<int> next = [];
        foreach (int state in states)
        {
            if (GlobPattern.IsAnyFolders(pattern[state]))
            {
                AddClosed(next, state);
            }
            else if (state < pattern.Count - 1 && GlobPattern.NameMatches(pattern[state], name))
            {
                AddClosed(next, state + 1);
            }
        }

        return next;
    }

    private List<int> Closed(List<int> states)
    {
        List<int> closed = [];
        foreach (int state in states)
        {
            AddClosed(closed, state);
        }

        return closed;
    }

    /// <summary>
    /// Adds a place in the pattern, and the place after it when it is a <c>**</c>, which may take no folder.
    /// </summary>
    private void AddClosed(List<int> states, int state)
    {
        int place = state;
        while (place < pattern.Count && !states.Contains(place))
        {
            states.Add(place);
            if (!GlobPattern.IsAnyFolders(pattern[place]))
            {
                return;
            }

            place++;
        }
    }

    private bool IsMatch(string path)
    {
        List<string> segments = GlobPattern.Split(path);
        if (!GlobPattern.Matches(pattern, segments))
        {
            return false;
        }

        foreach (IReadOnlyList<string> exclude in excludes)
        {
            if (GlobPattern.Matches(exclude, segments))
            {
                return false;
            }
        }

        return true;
    }

    private static string JoinPath(string directory, string name)
    {
        return directory.EndsWith('/') ? directory + name : directory + "/" + name;
    }

    /// <summary>
    /// An entry of a folder that the walk keeps: a subfolder it may enter, or a file whose name the pattern can match.
    /// </summary>
    /// <param name="Name">The name of the entry.</param>
    /// <param name="IsDirectory">True for a folder.</param>
    /// <param name="IsLink">True for a symbolic link.</param>
    private readonly record struct WalkEntry(string Name, bool IsDirectory, bool IsLink);
}
