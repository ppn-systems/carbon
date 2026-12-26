// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Serialization;

namespace Carbon.Architecture.Tests;

/// <summary>
/// The types the source generator's contexts of the production assemblies read: the roots their
/// <see cref="JsonSerializableAttribute"/>s name, and everything reachable from them through the members
/// the generator fills.
/// </summary>
internal static class DocumentTypes
{
    public static IReadOnlyList<Type> Roots() =>
        [.. RepositoryLayout.Assemblies
            .SelectMany(a => RepositoryLayout.GetTypesSafe(a.Assembly))
            .Where(t => !t.IsAbstract && typeof(JsonSerializerContext).IsAssignableFrom(t))
            .SelectMany(t => t.GetCustomAttributesData())
            .Where(a => a.AttributeType == typeof(JsonSerializableAttribute))
            .Select(a => (Type)a.ConstructorArguments[0].Value!)
            .Distinct()];

    public static IReadOnlyList<Type> Reachable(IEnumerable<Type> roots)
    {
        HashSet<Type> seen = [];
        List<Type> found = [];
        Stack<Type> pending = new(roots);
        while (pending.TryPop(out Type? type))
        {
            if (!seen.Add(type))
            {
                continue;
            }

            if (type.IsArray)
            {
                pending.Push(type.GetElementType()!);
                continue;
            }

            if (type.IsGenericType)
            {
                foreach (Type argument in type.GetGenericArguments())
                {
                    pending.Push(argument);
                }
            }

            if (type.IsEnum || type.Namespace?.StartsWith("Carbon.", StringComparison.Ordinal) != true)
            {
                continue;
            }

            found.Add(type);
            if (type.BaseType is { } inherited)
            {
                pending.Push(inherited);
            }

            foreach (PropertyInfo property in Members(type))
            {
                pending.Push(property.PropertyType);
            }

            foreach (CustomAttributeData derived in type.GetCustomAttributesData().Where(a => a.AttributeType == typeof(JsonDerivedTypeAttribute)))
            {
                pending.Push((Type)derived.ConstructorArguments[0].Value!);
            }
        }

        return found;
    }

    /// <summary>The properties the generator reads or writes, those of base types included.</summary>
    public static IEnumerable<PropertyInfo> Members(Type type)
    {
        for (Type? cursor = type; cursor is not null && cursor != typeof(object) && cursor != typeof(ValueType); cursor = cursor.BaseType)
        {
            foreach (PropertyInfo property in cursor.GetProperties(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                bool included = property.IsDefined(typeof(JsonIncludeAttribute), false);
                if (property.GetIndexParameters().Length > 0
                    || property.GetCustomAttribute<JsonIgnoreAttribute>() is { Condition: JsonIgnoreCondition.Always }
                    || (!included && property.GetMethod?.IsPublic != true))
                {
                    continue;
                }

                yield return property;
            }
        }
    }
}
