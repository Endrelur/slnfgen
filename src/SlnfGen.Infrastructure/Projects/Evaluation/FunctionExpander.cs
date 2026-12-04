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
    private const string StringClass = "System.String";
    private const string OSPlatformClass = "System.Runtime.InteropServices.OSPlatform";
    private const string DirectoryNameMethod = "GetDirectoryName";
    private const string CopyMethod = "Copy";
    private static readonly Dictionary<string, string> OSPlatformNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Windows"] = "WINDOWS",
        ["Linux"] = "LINUX",
        ["OSX"] = "OSX",
        ["FreeBSD"] = "FREEBSD",
    };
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
        if (call.IsMember)
        {
            return InvokeMember(call);
        }

        if (call.ClassName is not null)
        {
            return InvokeStatic(expander, call, file, line);
        }

        return InvokeOnValue(expander, call, file, line);
    }

    private static ValueOutcome InvokeMember(FunctionCall call)
    {
        if (IsNamed(call.ClassName!, OSPlatformClass) && OSPlatformNames.TryGetValue(call.Method, out string? name))
        {
            return ValueOutcome.Known(name);
        }

        return Unsupported($"{call.ClassName}::{call.Method}");
    }

    private static ValueOutcome InvokeStatic(TemplateExpander expander, FunctionCall call, SourceFile file, int line)
    {
        if (!TryArguments(expander, call, file, line, out string[] arguments, out ValueOutcome failure))
        {
            return failure;
        }

        if (call.ReadsOperatingSystem)
        {
            return OperatingSystemFunctions.Invoke(expander, call, arguments);
        }

        if (IsNamed(call.ClassName!, MSBuildClass))
        {
            return InvokeMSBuild(expander, call.Method, arguments, file);
        }

        if (IsNamed(call.ClassName!, PathClass) || IsNamed(call.ClassName!, StringClass))
        {
            return InvokeTextClass(call, arguments);
        }

        return Unsupported($"{call.ClassName}::{call.Method}");
    }

    private static ValueOutcome InvokeTextClass(FunctionCall call, string[] arguments)
    {
        if (IsNamed(call.ClassName!, PathClass) && IsNamed(call.Method, "Combine"))
        {
            return ValueOutcome.Known(CombineText(arguments));
        }

        if (IsNamed(call.ClassName!, PathClass) && IsNamed(call.Method, DirectoryNameMethod) && arguments.Length == 1)
        {
            return ValueOutcome.Known(PathFunctions.DirectoryNameOf(arguments[0]));
        }

        if (IsNamed(call.ClassName!, StringClass) && IsNamed(call.Method, CopyMethod) && arguments.Length == 1)
        {
            return ValueOutcome.Known(arguments[0]);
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

        return FrameworkFunction(method, arguments);
    }

    private static ValueOutcome FrameworkFunction(string method, string[] arguments)
    {
        if (arguments.Length == 1 && IsNamed(method, "GetTargetPlatformIdentifier"))
        {
            return MonikerPart(arguments[0], moniker => moniker.Platform);
        }

        if (arguments.Length == 1 && IsNamed(method, "GetTargetFrameworkIdentifier"))
        {
            return MonikerPart(arguments[0], moniker => TargetFrameworkTable.IdentifierOf(moniker.Family));
        }

        if (arguments.Length == 1 && IsNamed(method, "GetTargetFrameworkVersion"))
        {
            return MonikerPart(arguments[0], moniker => moniker.Version.ToString());
        }

        if (arguments.Length == 2 && IsNamed(method, "IsTargetFrameworkCompatible"))
        {
            return CompatibilityOf(arguments[0], arguments[1]);
        }

        return Unsupported($"MSBuild::{method}");
    }

    private static ValueOutcome MonikerPart(string moniker, Func<TargetFrameworkMoniker, string> part)
    {
        if (!TargetFrameworkTable.TryParse(moniker, out TargetFrameworkMoniker? parsed))
        {
            return Unsupported($"the moniker '{moniker}' is outside the framework table");
        }

        return ValueOutcome.Known(part(parsed));
    }

    private static ValueOutcome CompatibilityOf(string target, string candidate)
    {
        if (!TargetFrameworkTable.TryParse(target, out TargetFrameworkMoniker? parsedTarget)
            || !TargetFrameworkTable.TryParse(candidate, out TargetFrameworkMoniker? parsedCandidate))
        {
            return Unsupported($"IsTargetFrameworkCompatible('{target}', '{candidate}') has a moniker outside the framework table");
        }

        return ValueOutcome.Known(TargetFrameworkTable.IsCompatible(parsedTarget, parsedCandidate) ? TrueText : FalseText);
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

    private static ValueOutcome InvokeOnValue(TemplateExpander expander, FunctionCall call, SourceFile file, int line)
    {
        ValueOutcome value = call.Receiver is not null
            ? expander.Expand(call.Receiver, file, line)
            : expander.ValueOf(call.Property!, file, line);
        if (!value.IsKnown)
        {
            return value;
        }

        if (!TryArguments(expander, call, file, line, out string[] arguments, out ValueOutcome failure))
        {
            return failure;
        }

        return StringFunction(call.Method, value.Text!, arguments, call.Property ?? call.Receiver!.Raw);
    }

    private static ValueOutcome StringFunction(string method, string value, string[] arguments, string receiver)
    {
        if (arguments.Length == 1 && TryTest(method, value, arguments[0], out bool holds))
        {
            return ValueOutcome.Known(holds ? TrueText : FalseText);
        }

        if (arguments.Length == 2 && IsNamed(method, "Replace") && arguments[0].Length > 0)
        {
            return ValueOutcome.Known(value.Replace(arguments[0], arguments[1], StringComparison.Ordinal));
        }

        if (arguments.Length <= 1 && TryTrimOrCase(method, value, arguments, out string changed))
        {
            return ValueOutcome.Known(changed);
        }

        return Unsupported($"{receiver}.{method}");
    }

    /// <summary>
    /// Trims or changes the case of a text. Trim with no argument removes white space; with one argument it removes the characters
    /// of that argument, as the .NET overloads that take characters do.
    /// </summary>
    private static bool TryTrimOrCase(string method, string value, string[] arguments, out string changed)
    {
        if (IsNamed(method, "TrimEnd") || IsNamed(method, "TrimStart") || IsNamed(method, "Trim"))
        {
            changed = Trimmed(method, value, arguments.Length == 1 ? arguments[0] : string.Empty);
            return true;
        }

        if (arguments.Length == 0 && IsCaseFunction(method, out bool upper))
        {
            changed = upper ? value.ToUpperInvariant() : ToLowerInvariantText(value);
            return true;
        }

        changed = string.Empty;
        return false;
    }

    /// <summary>
    /// Trims white space when the characters are empty, and otherwise the characters of the argument, at the end, the start or both.
    /// </summary>
    private static string Trimmed(string method, string value, string characters)
    {
        char[] set = characters.Length > 0 ? characters.ToCharArray() : [];
        if (IsNamed(method, "TrimEnd"))
        {
            return set.Length == 0 ? value.TrimEnd() : value.TrimEnd(set);
        }

        if (IsNamed(method, "TrimStart"))
        {
            return set.Length == 0 ? value.TrimStart() : value.TrimStart(set);
        }

        return set.Length == 0 ? value.Trim() : value.Trim(set);
    }

    private static bool IsCaseFunction(string method, out bool upper)
    {
        upper = IsNamed(method, "ToUpperInvariant") || IsNamed(method, "ToUpper");
        return upper || IsNamed(method, "ToLowerInvariant") || IsNamed(method, "ToLower");
    }

    /// <summary>
    /// Lower-cases a text as MSBuild's ToLower and ToLowerInvariant do: the function under test is the lower-case call itself.
    /// </summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Globalization", "CA1308", Justification = "MSBuild's ToLower and ToLowerInvariant are the functions under test.")]
    private static string ToLowerInvariantText(string value)
    {
        return value.ToLowerInvariant();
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
