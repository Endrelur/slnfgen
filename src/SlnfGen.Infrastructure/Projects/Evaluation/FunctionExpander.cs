using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Evaluates the property functions that the evaluator supports, and reports any other function as unknown. The supported
/// functions are the path functions of MSBuild, Path.Combine, and the string functions on a property.
/// </summary>
internal static class FunctionExpander
{
    private const string MSBuildClass = "MSBuild";
    private const string PathClass = "System.IO.Path";
    private const string TrueText = "True";
    private const string FalseText = "False";
    private const char Slash = '/';
    private const char Backslash = '\\';

    /// <summary>
    /// Evaluates one function call.
    /// </summary>
    /// <param name="expander">Expands the arguments and reads the properties.</param>
    /// <param name="call">The call to evaluate.</param>
    /// <param name="file">The file that holds the call, which gives the folder that relative paths start from.</param>
    /// <param name="line">The line of the element, for the findings.</param>
    /// <returns>The value of the call, or the unknown value when the function is not supported or an argument is unknown.</returns>
    public static ValueOutcome Invoke(TemplateExpander expander, FunctionCall call, SourceFile file, int line)
    {
        if (call.ClassName is not null)
        {
            return InvokeStatic(expander, call, file, line);
        }

        return InvokeOnProperty(expander, call, file, line);
    }

    private static ValueOutcome InvokeStatic(TemplateExpander expander, FunctionCall call, SourceFile file, int line)
    {
        if (!TryArguments(expander, call, file, line, out string[] arguments, out ValueOutcome failure))
        {
            return failure;
        }

        if (IsNamed(call.ClassName!, MSBuildClass))
        {
            return InvokeMSBuild(expander, call.Method, arguments, file);
        }

        if (IsNamed(call.ClassName!, PathClass) && IsNamed(call.Method, "Combine"))
        {
            return ValueOutcome.Known(CombineText(arguments));
        }

        return Unsupported($"{call.ClassName}::{call.Method}");
    }

    private static ValueOutcome InvokeMSBuild(TemplateExpander expander, string method, string[] arguments, SourceFile file)
    {
        if (IsNamed(method, "GetPathOfFileAbove") || IsNamed(method, "GetDirectoryNameOfFileAbove"))
        {
            return FileAbove(expander, method, arguments, file);
        }

        if (IsNamed(method, "NormalizePath") || IsNamed(method, "NormalizeDirectory"))
        {
            return NormalizedValue(method, arguments, file);
        }

        if (IsNamed(method, "EnsureTrailingSlash") && arguments.Length == 1)
        {
            return ValueOutcome.Known(arguments[0].Length == 0 ? string.Empty : WithTrailingSlash(arguments[0]));
        }

        return Unsupported($"MSBuild::{method}");
    }

    private static ValueOutcome FileAbove(TemplateExpander expander, string method, string[] arguments, SourceFile file)
    {
        if (IsNamed(method, "GetPathOfFileAbove"))
        {
            string start = arguments.Length > 1 ? arguments[1] : file.Directory;
            string? found = expander.Probes.FileAbove(arguments[0], DirectoryOf(file, start).Value);
            return ValueOutcome.Known(found ?? string.Empty);
        }

        string? directoryOf = expander.Probes.FileAbove(arguments[1], DirectoryOf(file, arguments[0]).Value);
        return ValueOutcome.Known(directoryOf is null ? string.Empty : ProjectPath.From(directoryOf).Directory.Value);
    }

    private static ValueOutcome NormalizedValue(string method, string[] arguments, SourceFile file)
    {
        string normalized = NormalizedPath(file, arguments).Value;
        return ValueOutcome.Known(IsNamed(method, "NormalizeDirectory") ? WithTrailingSlash(normalized) : normalized);
    }

    private static ValueOutcome InvokeOnProperty(TemplateExpander expander, FunctionCall call, SourceFile file, int line)
    {
        ValueOutcome value = expander.ValueOf(call.Property!, file, line);
        if (!value.IsKnown)
        {
            return value;
        }

        if (!TryArguments(expander, call, file, line, out string[] arguments, out ValueOutcome failure))
        {
            return failure;
        }

        return StringFunction(call.Method, value.Text!, arguments, call.Property!);
    }

    private static ValueOutcome StringFunction(string method, string value, string[] arguments, string property)
    {
        if (arguments.Length == 1 && TryTest(method, value, arguments[0], out bool holds))
        {
            return ValueOutcome.Known(holds ? TrueText : FalseText);
        }

        if (arguments.Length == 2 && IsNamed(method, "Replace") && arguments[0].Length > 0)
        {
            return ValueOutcome.Known(value.Replace(arguments[0], arguments[1], StringComparison.Ordinal));
        }

        return Unsupported($"{property}.{method}");
    }

    private static bool TryTest(string method, string value, string argument, out bool holds)
    {
        if (IsNamed(method, "EndsWith"))
        {
            holds = value.EndsWith(argument, StringComparison.Ordinal);
            return true;
        }

        if (IsNamed(method, "StartsWith"))
        {
            holds = value.StartsWith(argument, StringComparison.Ordinal);
            return true;
        }

        if (IsNamed(method, "Contains"))
        {
            holds = value.Contains(argument, StringComparison.Ordinal);
            return true;
        }

        holds = false;
        return false;
    }

    private static bool TryArguments(
        TemplateExpander expander,
        FunctionCall call,
        SourceFile file,
        int line,
        out string[] arguments,
        out ValueOutcome failure)
    {
        arguments = new string[call.Arguments.Count];
        for (int index = 0; index < arguments.Length; index++)
        {
            ValueOutcome value = expander.Expand(call.Arguments[index], file, line);
            if (!value.IsKnown)
            {
                failure = value;
                return false;
            }

            arguments[index] = value.Text!;
        }

        failure = ValueOutcome.Known(string.Empty);
        return true;
    }

    private static bool IsNamed(string name, string expected)
    {
        return name.Equals(expected, StringComparison.OrdinalIgnoreCase);
    }

    private static ProjectPath DirectoryOf(SourceFile file, string start)
    {
        return ProjectPath.From(file.Directory).Combine(start);
    }

    private static ProjectPath NormalizedPath(SourceFile file, string[] parts)
    {
        var result = ProjectPath.From(file.Directory);
        foreach (string part in parts)
        {
            result = result.Combine(part);
        }

        return result;
    }

    private static string CombineText(string[] parts)
    {
        string combined = parts.Length == 0 ? string.Empty : parts[0];
        for (int index = 1; index < parts.Length; index++)
        {
            combined = JoinOne(combined, parts[index]);
        }

        return combined;
    }

    private static string JoinOne(string left, string right)
    {
        if (ProjectPath.IsRooted(right) || left.Length == 0)
        {
            return right;
        }

        return IsSeparator(left[^1]) ? left + right : left + Slash + right;
    }

    private static string WithTrailingSlash(string path)
    {
        return path.Length > 0 && IsSeparator(path[^1]) ? path : path + Slash;
    }

    private static bool IsSeparator(char character)
    {
        return character is Slash or Backslash;
    }

    private static ValueOutcome Unsupported(string name)
    {
        return ValueOutcome.Unknown($"the function '{name}' is not supported");
    }
}
