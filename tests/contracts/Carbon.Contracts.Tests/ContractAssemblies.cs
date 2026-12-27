// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Nalix.Abstractions.Networking.Packets;

namespace Carbon.Contracts.Tests;

/// <summary>
/// Every contract module next to the test binaries, found and not listed, so a new module is checked without anyone
/// remembering it, and what each of them declares.
/// </summary>
internal static class ContractAssemblies
{
    private const string Prefix = "Carbon.Contracts.";

    public static IReadOnlyList<Assembly> All { get; } =
    [
        .. Directory.GetFiles(AppContext.BaseDirectory, Prefix + "*.dll")
            .Select(static path => Path.GetFileNameWithoutExtension(path))
            .Where(static name => !name.EndsWith(".Tests", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(static name => Assembly.Load(new AssemblyName(name))),
    ];

    /// <summary>Gets every type a module declares, without what the compiler and the generator add.</summary>
    public static IEnumerable<Type> Types =>
        All.SelectMany(static a => a.GetTypes())
            .Where(static t => !t.IsNested && t.Namespace?.StartsWith(Prefix, StringComparison.Ordinal) == true);

    public static IEnumerable<Type> Packets =>
        Types.Where(static t => t is { IsClass: true, IsAbstract: false } && typeof(IPacketStaticOpcode).IsAssignableFrom(t));

    public static IEnumerable<Type> OpCodeClasses =>
        Types.Where(static t => t is { IsClass: true, IsAbstract: true, IsSealed: true } && t.Name.EndsWith("OpCode", StringComparison.Ordinal));

    /// <summary>Gets the module a type of the contracts belongs to: <c>Items</c>, <c>Social</c>.</summary>
    public static string ModuleOf(Type type) => type.Assembly.GetName().Name![Prefix.Length..];

    public static ushort OpCodeOf(Type packet) =>
        (ushort)packet.GetProperty(nameof(IPacketStaticOpcode.StaticOpCode), BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;
}
