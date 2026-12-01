using System.Reflection;

namespace SlnfGen.ArchitectureTests.Support;

/// <summary>
/// Builds the names that the compiler writes to the XML documentation file, so that a type or a member can be looked up
/// there. A method is looked up without its parameter list, because one name can have several overloads.
/// </summary>
internal static class DocumentationNames
{
    private const char ParameterListStart = '(';
    private const string MethodArityMarker = "``";

    /// <summary>
    /// Gets the documentation name of a type, such as T:SlnfGen.Domain.Results.Result, or of a nested type with its outer type.
    /// </summary>
    /// <param name="type">The type to name.</param>
    /// <returns>The name with the T: prefix.</returns>
    public static string OfType(Type type)
    {
        return "T:" + TypeNameWithoutPrefix(type);
    }

    /// <summary>
    /// Gets the documentation name of a member that the type declares, such as P:Ns.Type.Name or M:Ns.Type.#ctor.
    /// </summary>
    /// <param name="declaringType">The type that declares the member.</param>
    /// <param name="member">The member to name.</param>
    /// <returns>The documentation name, or null when the member kind has no documentation entry.</returns>
    public static string? OfMember(Type declaringType, MemberInfo member)
    {
        string? prefix = PrefixOf(member);
        if (prefix is null)
        {
            return null;
        }

        string nameInDocumentation = member.Name is ".ctor" or ".cctor" ? "#ctor" : member.Name;
        return $"{prefix}:{TypeNameWithoutPrefix(declaringType)}.{nameInDocumentation}";
    }

    /// <summary>
    /// Removes the parameter list and the generic arity of a method from a documentation name, so that every overload and
    /// every generic method has the same key. A generic type keeps its arity, because Result and Result`1 are two types.
    /// </summary>
    /// <param name="documentationName">The name as the file writes it.</param>
    /// <returns>The name without the parameter list and the method arity.</returns>
    public static string WithoutParameters(string documentationName)
    {
        int parameterListStart = documentationName.IndexOf(ParameterListStart, StringComparison.Ordinal);
        string withoutParameters = parameterListStart < 0 ? documentationName : documentationName[..parameterListStart];
        int methodArityStart = withoutParameters.IndexOf(MethodArityMarker, StringComparison.Ordinal);
        return methodArityStart < 0 ? withoutParameters : withoutParameters[..methodArityStart];
    }

    private static string? PrefixOf(MemberInfo member)
    {
        return member switch
        {
            FieldInfo => "F",
            PropertyInfo => "P",
            EventInfo => "E",
            MethodBase => "M",
            _ => null,
        };
    }

    private static string TypeNameWithoutPrefix(Type type)
    {
        if (type.DeclaringType is { } outerType)
        {
            return TypeNameWithoutPrefix(outerType) + "." + type.Name;
        }

        return type.Namespace + "." + type.Name;
    }
}
