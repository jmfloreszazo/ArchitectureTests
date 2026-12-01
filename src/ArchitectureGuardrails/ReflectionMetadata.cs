using System.Reflection;
using System.Runtime.CompilerServices;

namespace ArchitectureGuardrails;

/// <summary>Small reflection helpers for explicit architecture assertions.</summary>
public static class ReflectionMetadata
{
    /// <summary>Matches an exact namespace or its descendants using ordinal, segment-aware comparison.</summary>
    public static bool IsInNamespace(string? candidate, string expected)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(expected);
        return candidate is not null && (candidate.Equals(expected, StringComparison.Ordinal)
            || candidate.StartsWith(expected + ".", StringComparison.Ordinal));
    }

    /// <summary>Returns true for compiler-generated types (closures, async/iterator state machines, anonymous types) and types nested in them.</summary>
    /// <remarks>Exclude these from naming or inheritance selections; keep them for dependency rules if incidental body-level detection is useful.</remarks>
    public static bool IsCompilerGenerated(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        for (Type? current = type; current is not null; current = current.DeclaringType)
        {
            if (current.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Collects types from declared signatures, bases, interfaces and generic constraints of one type.</summary>
    /// <remarks>
    /// Unwraps arrays, by-reference types and generic arguments. Does not inspect method bodies, attributes, local
    /// variables, the type's nested types or transitive dependencies. Assembly-wide selections such as
    /// <see cref="Assembly.GetTypes"/> also return nested and compiler-generated types (closures and async/iterator
    /// state machines); inspecting those can incidentally expose some body-level dependencies, but that coverage
    /// depends on compiler lowering and is not guaranteed.
    /// </remarks>
    public static IReadOnlySet<Type> SignatureDependencies(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic
            | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        var dependencies = new HashSet<Type>();
        var visited = new HashSet<Type>();

        if (type.BaseType is { } baseType)
        {
            Add(baseType);
        }

        foreach (var contract in type.GetInterfaces())
        {
            Add(contract);
        }

        foreach (var argument in type.GetGenericArguments())
        {
            Add(argument);
        }

        foreach (var field in type.GetFields(flags))
        {
            Add(field.FieldType);
        }

        foreach (var property in type.GetProperties(flags))
        {
            Add(property.PropertyType);
            AddParameters(property.GetIndexParameters());
        }

        foreach (var eventInfo in type.GetEvents(flags))
        {
            if (eventInfo.EventHandlerType is { } handlerType)
            {
                Add(handlerType);
            }
        }

        foreach (var constructor in type.GetConstructors(flags))
        {
            AddParameters(constructor.GetParameters());
        }

        foreach (var method in type.GetMethods(flags))
        {
            Add(method.ReturnType);
            AddParameters(method.GetParameters());
            foreach (var argument in method.GetGenericArguments())
            {
                Add(argument);
            }
        }

        return dependencies;

        void AddParameters(ParameterInfo[] parameters)
        {
            foreach (var parameter in parameters)
            {
                Add(parameter.ParameterType);
            }
        }

        void Add(Type dependency)
        {
            if (!visited.Add(dependency))
            {
                return;
            }

            if (dependency.HasElementType)
            {
                Add(dependency.GetElementType()!);
                return;
            }

            if (dependency.IsGenericParameter)
            {
                foreach (var constraint in dependency.GetGenericParameterConstraints())
                {
                    Add(constraint);
                }

                return;
            }

            dependencies.Add(dependency.IsGenericType ? dependency.GetGenericTypeDefinition() : dependency);
            foreach (var argument in dependency.GetGenericArguments())
            {
                Add(argument);
            }
        }
    }
}
