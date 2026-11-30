using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SlnfGen.Infrastructure.Filters;

/// <summary>
/// Converts a solution filter to and from the Visual Studio <c>.slnf</c> layout. Paths are written with escaped
/// backslashes, as Visual Studio writes them, so that a file generated here does not show as changed in a diff.
/// </summary>
internal static class SlnfDocumentFormat
{
    private const char UnixSeparator = '/';
    private const char WindowsSeparator = '\\';
    private const byte LineFeed = (byte)'\n';

    private static readonly JsonWriterOptions WriterOptions = new()
    {
        Indented = true,
        IndentSize = 2,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>
    /// Serialises a filter to the bytes of a file.
    /// </summary>
    /// <param name="filter">The filter to serialise. Its projects are already sorted.</param>
    /// <returns>UTF-8 bytes without a byte order mark, ending with one line feed.</returns>
    public static byte[] Serialise(SolutionFilter filter)
    {
        using MemoryStream buffer = new();
        using (Utf8JsonWriter writer = new(buffer, WriterOptions))
        {
            WriteDocument(writer, filter);
        }

        buffer.WriteByte(LineFeed);
        return buffer.ToArray();
    }

    /// <summary>
    /// Reads a filter from its parsed JSON.
    /// </summary>
    /// <param name="root">The parsed file content.</param>
    /// <param name="fullPath">The filter file, named in any failure.</param>
    /// <returns>The filter with forward-slash paths, or a failure that names the missing or mistyped part.</returns>
    public static Result<SolutionFilter> Parse(JsonNode root, string fullPath)
    {
        if (root is not JsonObject document || document["solution"] is not JsonObject solution)
        {
            return Unreadable<SolutionFilter>(fullPath, "does not have a 'solution' object");
        }

        return TextOf(solution, "path", fullPath).Bind(solutionPath =>
            ProjectsOf(solution, fullPath).Map(projects =>
                SolutionFilter.Create(ProjectPath.From(solutionPath).Value, projects.Select(ProjectPath.From))));
    }

    private static void WriteDocument(Utf8JsonWriter writer, SolutionFilter filter)
    {
        writer.WriteStartObject();
        writer.WriteStartObject("solution");
        writer.WriteString("path", ToWindowsSeparators(filter.SolutionPath));
        writer.WriteStartArray("projects");
        foreach (ProjectPath project in filter.Projects)
        {
            writer.WriteStringValue(ToWindowsSeparators(project.Value));
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
        writer.WriteEndObject();
    }

    private static string ToWindowsSeparators(string path)
    {
        return path.Replace(UnixSeparator, WindowsSeparator);
    }

    private static Result<string> TextOf(JsonObject solution, string name, string fullPath)
    {
        if (solution[name] is JsonValue value && value.TryGetValue(out string? text))
        {
            return Result.Success(text);
        }

        return Unreadable<string>(fullPath, $"has no text in 'solution.{name}'");
    }

    private static Result<List<string>> ProjectsOf(JsonObject solution, string fullPath)
    {
        if (solution["projects"] is not JsonArray entries)
        {
            return Unreadable<List<string>>(fullPath, "has no 'solution.projects' list");
        }

        List<string> projects = [];
        for (int index = 0; index < entries.Count; index++)
        {
            if (entries[index] is not JsonValue entry || !entry.TryGetValue(out string? project))
            {
                return Unreadable<List<string>>(fullPath, $"has a non-text entry at 'solution.projects[{index}]'");
            }

            projects.Add(project);
        }

        return Result.Success(projects);
    }

    private static Result<T> Unreadable<T>(string fullPath, string problem)
    {
        return Result.Failure<T>(new Error(
            Code: ErrorCode.FilterUnreadable,
            Message: $"Filter file '{fullPath}' {problem}. Regenerate it with 'slnfgen generate' or fix the file.",
            Path: fullPath));
    }
}
