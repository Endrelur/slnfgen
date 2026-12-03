namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The operating systems of the operating-system dimension: windows, linux and osx, in the order of the enumeration. The value of
/// the dimension is held in the global property <see cref="DimensionValues.OperatingSystemProperty"/>, and $(OS) is derived from it.
/// </summary>
internal static class OperatingSystems
{
    /// <summary>
    /// The operating system of Windows.
    /// </summary>
    public const string Windows = "windows";

    /// <summary>
    /// The operating system of Linux.
    /// </summary>
    public const string Linux = "linux";

    /// <summary>
    /// The operating system of macOS.
    /// </summary>
    public const string Osx = "osx";

    /// <summary>
    /// The name that a statement reads to need the operating-system dimension when the configuration does not set $(OS): the property
    /// $(OS). A configured OS is a global name, so it is no longer relevant to a statement, and this name is then not read.
    /// </summary>
    public const string ReadName = "OS";

    /// <summary>
    /// The name that a statement reads for an operating-system function. The functions read the machine, not the $(OS) property, so
    /// this name stays relevant when the configuration sets $(OS): a configured OS must not switch the union over the systems off.
    /// It is not a property name, so no file can define it.
    /// </summary>
    public const string FunctionReadName = "SlnfGen:OperatingSystemFunction";

    /// <summary>
    /// Tells whether a name is one that a statement reads for the operating-system dimension: $(OS), or a function.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>True for either name.</returns>
    public static bool IsReadName(string name)
    {
        return string.Equals(name, ReadName, StringComparison.OrdinalIgnoreCase) || string.Equals(name, FunctionReadName, StringComparison.Ordinal);
    }

    /// <summary>
    /// Every operating system, in the order of the enumeration.
    /// </summary>
    public static readonly string[] All = [Windows, Linux, Osx];

    private const string WindowsNt = "Windows_NT";
    private const string Unix = "Unix";

    /// <summary>
    /// Gives the value of $(OS) for an operating system: Windows_NT on Windows, Unix on Linux and macOS.
    /// </summary>
    /// <param name="system">The operating system.</param>
    /// <returns>The value.</returns>
    public static string VariableOf(string system)
    {
        return string.Equals(system, Windows, StringComparison.Ordinal) ? WindowsNt : Unix;
    }

    /// <summary>
    /// Tells whether an operating-system name, as MSBuild writes it, names the operating system: Windows, Linux or OSX, without case.
    /// </summary>
    /// <param name="system">The operating system.</param>
    /// <param name="name">The name, such as Windows, linux or WINDOWS.</param>
    /// <returns>True when the names are the same.</returns>
    public static bool IsNamed(string system, string name)
    {
        return string.Equals(DisplayName(system), name, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Tells whether an operating system is Unix-like, as MSBuild's IsOSUnixLike is: Linux and macOS.
    /// </summary>
    /// <param name="system">The operating system.</param>
    /// <returns>True for Linux and macOS.</returns>
    public static bool IsUnixLike(string system)
    {
        return !string.Equals(system, Windows, StringComparison.Ordinal);
    }

    /// <summary>
    /// Gives the name of an operating system as the functions of MSBuild and .NET write it.
    /// </summary>
    /// <param name="system">The operating system.</param>
    /// <returns>Windows, Linux or OSX.</returns>
    public static string DisplayName(string system)
    {
        return system switch
        {
            Windows => "Windows",
            Linux => "Linux",
            _ => "OSX",
        };
    }
}
