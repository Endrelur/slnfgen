using System.Reflection;

namespace SlnfGen.ArchitectureTests.Support;

/// <summary>
/// Lists the types that a type names in its declaration and in the signatures of its members: its base type, its interfaces,
/// and the types of its fields, properties, events, parameters and return values. Generic arguments and element types are
/// included, so a type hidden inside List&lt;T&gt; or an array is still found.
/// </summary>
internal static class TypeReferences
{
    private const BindingFlags DeclaredMembers = BindingFlags.Public
        | BindingFlags.NonPublic
        | BindingFlags.Instance
        | BindingFlags.Static
        | BindingFlags.DeclaredOnly;

    /// <summary>
    /// Lists the distinct types that the declaration of a type and the signatures of its members name.
    /// </summary>
    /// <param name="type">The type whose references to list.</param>
    /// <returns>The referenced types, without duplicates.</returns>
    public static IReadOnlyList<Type> Of(Type type)
    {
        HashSet<Type> referenced = [];
        if (type.BaseType is { } baseType)
        {
            AddWithComponents(referenced, baseType);
        }

        foreach (Type interfaceType in type.GetInterfaces())
        {
            AddWithComponents(referenced, interfaceType);
        }

        foreach (MemberInfo member in type.GetMembers(DeclaredMembers))
        {
            foreach (Type memberType in SignatureTypes(member))
            {
                AddWithComponents(referenced, memberType);
            }
        }

        return referenced.ToList();
    }

    private static IEnumerable<Type> SignatureTypes(MemberInfo member)
    {
        return member switch
        {
            FieldInfo field => [field.FieldType],
            PropertyInfo property => [property.PropertyType],
            EventInfo handlerEvent => handlerEvent.EventHandlerType is { } handlerType ? [handlerType] : [],
            MethodInfo method => [method.ReturnType, .. ParameterTypes(method)],
            ConstructorInfo constructor => ParameterTypes(constructor),
            _ => [],
        };
    }

    private static IEnumerable<Type> ParameterTypes(MethodBase method)
    {
        return method.GetParameters().Select(parameter => parameter.ParameterType);
    }

    private static void AddWithComponents(HashSet<Type> referenced, Type type)
    {
        if (type.HasElementType)
        {
            AddWithComponents(referenced, type.GetElementType()!);
            return;
        }

        if (type.IsGenericParameter || !referenced.Add(type))
        {
            return;
        }

        AddGenericArguments(referenced, type);
    }

    private static void AddGenericArguments(HashSet<Type> referenced, Type type)
    {
        if (!type.IsGenericType)
        {
            return;
        }

        foreach (Type argument in type.GetGenericArguments())
        {
            AddWithComponents(referenced, argument);
        }
    }
}
