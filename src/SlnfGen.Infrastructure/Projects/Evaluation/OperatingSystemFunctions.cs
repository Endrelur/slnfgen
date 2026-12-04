namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The functions that decide an operating-system condition: MSBuild::IsOSPlatform, MSBuild::IsOSUnixLike,
/// RuntimeInformation::IsOSPlatform, and OperatingSystem::IsWindows, IsLinux, IsMacOS and IsFreeBSD. Each of them reads the
/// operating-system dimension, so a statement that calls one makes the dimension enumerated for its project.
/// </summary>
internal static class OperatingSystemFunctions
{
    private const string MSBuildClass = "MSBuild";
    private const string RuntimeClass = "System.Runtime.InteropServices.RuntimeInformation";
    private const string OperatingSystemClass = "System.OperatingSystem";
    private const string IsOSPlatform = "IsOSPlatform";
    private const string IsOSUnixLike = "IsOSUnixLike";

    private static readonly Dictionary<string, string> OperatingSystemMembers = new(StringComparer.OrdinalIgnoreCase)
    {
        ["IsWindows"] = "Windows",
        ["IsLinux"] = "Linux",
        ["IsMacOS"] = "OSX",
        ["IsFreeBSD"] = "FreeBSD",
    };

    /// <summary>
    /// Tells whether a call is an operating-system function.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <returns>True when the call reads the operating system.</returns>
    public static bool Reads(FunctionCall call)
    {
        if (call.ClassName is null)
        {
            return false;
        }

        if (string.Equals(call.ClassName, MSBuildClass, StringComparison.OrdinalIgnoreCase))
        {
            return string.Equals(call.Method, IsOSPlatform, StringComparison.OrdinalIgnoreCase)
                || string.Equals(call.Method, IsOSUnixLike, StringComparison.OrdinalIgnoreCase);
        }

        if (string.Equals(call.ClassName, RuntimeClass, StringComparison.OrdinalIgnoreCase))
        {
            return string.Equals(call.Method, IsOSPlatform, StringComparison.OrdinalIgnoreCase);
        }

        return string.Equals(call.ClassName, OperatingSystemClass, StringComparison.OrdinalIgnoreCase)
            && OperatingSystemMembers.ContainsKey(call.Method);
    }

    /// <summary>
    /// Evaluates an operating-system function against the operating system of the evaluation.
    /// </summary>
    /// <param name="expander">The expander, which holds the operating system of the evaluation.</param>
    /// <param name="call">The call, which must be one that <see cref="Reads"/> accepts.</param>
    /// <param name="arguments">The expanded arguments.</param>
    /// <returns>True or false, or the unknown value when the operating system is not decided or the arguments do not fit.</returns>
    public static ValueOutcome Invoke(TemplateExpander expander, FunctionCall call, string[] arguments)
    {
        if (!expander.Properties.TryGet(DimensionValues.OperatingSystemProperty, out ValueOutcome system) || !system.IsKnown)
        {
            return ValueOutcome.Unknown($"the function '{call.ClassName}::{call.Method}' needs the operating system, which is not decided");
        }

        string current = system.Text!;
        if (string.Equals(call.ClassName, OperatingSystemClass, StringComparison.OrdinalIgnoreCase) && arguments.Length == 0)
        {
            return Bool(OperatingSystems.IsNamed(current, OperatingSystemMembers[call.Method]));
        }

        if (string.Equals(call.Method, IsOSUnixLike, StringComparison.OrdinalIgnoreCase) && arguments.Length == 0)
        {
            return Bool(OperatingSystems.IsUnixLike(current));
        }

        if (string.Equals(call.Method, IsOSPlatform, StringComparison.OrdinalIgnoreCase) && arguments.Length == 1)
        {
            return Bool(OperatingSystems.IsNamed(current, arguments[0]));
        }

        return ValueOutcome.Unknown($"the function '{call.ClassName}::{call.Method}' is not called with the arguments that it takes");
    }

    private static ValueOutcome Bool(bool value)
    {
        return ValueOutcome.Known(value ? "True" : "False");
    }
}
