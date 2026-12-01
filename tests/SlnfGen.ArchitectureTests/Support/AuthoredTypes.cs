using System.CodeDom.Compiler;
using System.Runtime.CompilerServices;

namespace SlnfGen.ArchitectureTests.Support;

/// <summary>
/// Tells which types a person wrote, so that documentation rules skip the output of the compiler and of generators.
/// </summary>
internal static class AuthoredTypes
{
    /// <summary>
    /// Tells whether the type was written by a person. A type that the compiler or a generator emitted, or that is nested in
    /// such a type, has no summary by design, so it is not checked.
    /// </summary>
    /// <param name="type">The type to check.</param>
    /// <returns>True when the type should have a summary.</returns>
    public static bool Is(Type type)
    {
        for (Type? current = type; current is not null; current = current.DeclaringType)
        {
            if (IsCompilerOwned(current))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsCompilerOwned(Type type)
    {
        return type.Name.Contains('<', StringComparison.Ordinal)
            || Attribute.IsDefined(type, typeof(CompilerGeneratedAttribute))
            || Attribute.IsDefined(type, typeof(GeneratedCodeAttribute));
    }
}
