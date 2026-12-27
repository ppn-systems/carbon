// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Nalix.Abstractions.Serialization;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>
/// An unmanaged row (ADR-191 D7) is copied to the wire as it lies in memory, so it has no padding and its fields lie in
/// the order of their <c>[SerializeOrder]</c>.
/// </summary>
public sealed class WireRowLayoutTests
{
    private const BindingFlags Instance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    private static readonly Type[] s_rows =
    [
        .. ContractAssemblies.Types
            .Where(static t => t.IsValueType && !t.IsEnum && t.Name.EndsWith("Wire", StringComparison.Ordinal))
            .Where(static t => !ContainsReferences(t)),
    ];

    [Fact]
    public void UnmanagedRows_HaveNoPadding()
    {
        Assert.NotEmpty(s_rows);
        Assert.Empty(s_rows
            .Where(static t => SizeOf(t) != t.GetFields(Instance).Sum(static f => SizeOf(f.FieldType)))
            .Select(static t => t.Name));
    }

    [Fact]
    public void UnmanagedRows_LieInMemoryInSerializeOrder()
    {
        Assert.Empty(s_rows
            .Where(static t => !t.GetFields(Instance)
                .OrderBy(static f => f.MetadataToken)
                .Select(static f => f.Name)
                .SequenceEqual(t.GetProperties(Instance)
                    .Select(static p => (p.Name, p.GetCustomAttribute<SerializeOrderAttribute>()?.Order))
                    .Where(static p => p.Order is not null)
                    .OrderBy(static p => p.Order)
                    .Select(static p => $"<{p.Name}>k__BackingField")))
            .Select(static t => t.Name));
    }

    private static int SizeOf(Type type) =>
        (int)typeof(Unsafe).GetMethod(nameof(Unsafe.SizeOf))!.MakeGenericMethod(type).Invoke(null, null)!;

    private static bool ContainsReferences(Type type) =>
        (bool)typeof(RuntimeHelpers).GetMethod(nameof(RuntimeHelpers.IsReferenceOrContainsReferences))!
            .MakeGenericMethod(type).Invoke(null, null)!;
}
