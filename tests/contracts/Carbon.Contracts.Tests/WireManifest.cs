// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Tests;

/// <summary>The wire as text: what a golden file holds and a review reads.</summary>
internal static class WireManifest
{
    /// <summary>One line per packet, by opcode: number, full name, <c>order:name:type</c> of each field.</summary>
    public static IEnumerable<string> Packets() =>
        ContractAssemblies.Packets
            .OrderBy(ContractAssemblies.OpCodeOf)
            .Select(static t => $"0x{ContractAssemblies.OpCodeOf(t):X4} {t.FullName}{Fields(t)}");

    /// <summary>One line per row (a serialized type that is no packet) and per public enum, by name.</summary>
    public static IEnumerable<string> DataTypes() =>
        ContractAssemblies.Types
            .Where(static t => t.IsPublic && (t.IsEnum || (IsRow(t) && !ContractAssemblies.Packets.Contains(t))))
            .OrderBy(static t => t.FullName, StringComparer.Ordinal)
            .Select(static t => t.IsEnum ? Enumeration(t) : $"row {t.FullName}{Fields(t)}");

    private static bool IsRow(Type type) => type.GetCustomAttribute<SerializePackableAttribute>() is not null;

    private static string Fields(Type type) =>
        string.Concat(type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Select(static p => (Property: p, p.GetCustomAttribute<SerializeOrderAttribute>()?.Order))
            .Where(static f => f.Order is not null)
            .OrderBy(static f => f.Order)
            .Select(static f => $" {f.Order}:{f.Property.Name}:{NameOf(f.Property.PropertyType)}"));

    private static string Enumeration(Type type)
    {
        IEnumerable<string> values = type.GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(static f => (f.Name, Value: Convert.ToUInt64(f.GetRawConstantValue(), CultureInfo.InvariantCulture)))
            .OrderBy(static v => v.Value)
            .ThenBy(static v => v.Name, StringComparer.Ordinal)
            .Select(static v => $" {v.Name}={v.Value.ToString(CultureInfo.InvariantCulture)}");
        string flags = type.GetCustomAttribute<FlagsAttribute>() is null ? string.Empty : " flags";
        return $"enum {type.FullName} : {NameOf(Enum.GetUnderlyingType(type))}{flags}{string.Concat(values)}";
    }

    private static string NameOf(Type type)
    {
        if (type.IsArray)
        {
            return NameOf(type.GetElementType()!) + "[]";
        }

        if (type.IsGenericType)
        {
            string name = type.Name[..type.Name.IndexOf('`', StringComparison.Ordinal)];
            return $"{name}<{string.Join(',', type.GetGenericArguments().Select(NameOf))}>";
        }

        return type.Namespace == nameof(System) ? type.Name : type.FullName!;
    }
}
