using System.Reflection;
using System.Runtime.CompilerServices;

namespace SlnfGen.ArchitectureTests.Support;

/// <summary>
/// Lists the public members that a person declared on a type. Property and event accessors and compiler output are left out,
/// because the documentation names the property or the event, not its accessors.
/// </summary>
internal static class PublicMembers
{
    private const BindingFlags PublicDeclaredMembers = BindingFlags.Public
        | BindingFlags.Instance
        | BindingFlags.Static
        | BindingFlags.DeclaredOnly;

    private static readonly string[] AccessorPrefixes = ["get_", "set_", "add_", "remove_"];

    /// <summary>
    /// Lists the public members that the type declares and a person wrote.
    /// </summary>
    /// <param name="type">The type whose members to list.</param>
    /// <returns>The members, in metadata order.</returns>
    public static IEnumerable<MemberInfo> AuthoredOn(Type type)
    {
        return type.GetMembers(PublicDeclaredMembers).Where(IsAuthored);
    }

    private static bool IsAuthored(MemberInfo member)
    {
        if (!AuthoredTypes.Is(member.DeclaringType!) || Attribute.IsDefined(member, typeof(CompilerGeneratedAttribute)))
        {
            return false;
        }

        if (member is FieldInfo { IsSpecialName: true })
        {
            return false;
        }

        return member is not MethodInfo method || !method.IsSpecialName || !IsAccessor(method.Name);
    }

    private static bool IsAccessor(string methodName)
    {
        return AccessorPrefixes.Any(prefix => methodName.StartsWith(prefix, StringComparison.Ordinal));
    }
}
