// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Carbon.Testing;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>
/// ADR-191 D6: every text and list a client sends has a bound, the packet checks it, and <c>c2s-bounds.v1.txt</c> holds
/// the numbers. Each bound is run at its maximum, one above and <see langword="null"/>, and a text with characters of
/// more than one byte, which says whether the bound counts bytes too. <c>CARBON_WRITE_WIRE_GOLDEN=1</c> writes the file.
/// </summary>
public sealed class C2sBoundsTests
{
    // Three bytes in UTF-8, one character.
    private const char Wide = '€';

    private static IEnumerable<Type> ClientPackets =>
        ContractAssemblies.Packets
            .Where(static t => t.Namespace!.EndsWith(".C2S", StringComparison.Ordinal))
            .OrderBy(static t => t.FullName, StringComparer.Ordinal);

    [Fact]
    public void EveryTextAndList_ShouldHaveABoundItsPacketChecks()
    {
        List<string> lines = [];
        foreach (Type packet in ClientPackets)
        {
            foreach (PropertyInfo property in Unbounded(packet))
            {
                Assert.True(
                    typeof(IPacketValidatable).IsAssignableFrom(packet),
                    $"{packet.Name}.{property.Name} is sent by a client, so the packet implements IPacketValidatable.");
                lines.Add($"{packet.FullName}.{property.Name} {Probe(packet, property)}");
            }
        }

        Check(lines);
    }

    [Fact]
    public void Rows_ShouldHoldNoTextOrList_OfTheirOwn()
    {
        foreach (Type row in ClientPackets.SelectMany(Unbounded)
            .Where(static p => p.PropertyType.IsArray)
            .Select(static p => p.PropertyType.GetElementType()!)
            .Where(static t => t.GetCustomAttribute<SerializePackableAttribute>() is not null))
        {
            Assert.Empty(Unbounded(row));
        }
    }

    [Fact]
    public void Validate_ShouldAllocateNothing_ForAPacketWithinItsBounds()
    {
        foreach (Type packet in ClientPackets.Where(static t => typeof(IPacketValidatable).IsAssignableFrom(t)))
        {
            IPacketValidatable instance = (IPacketValidatable)Blank(packet);
            AllocationResult window = AllocationProbe.Measure(1000, warmupIterations: 1000, _ => instance.Validate(out string? _));
            Assert.True(window.Bytes == 0L, $"{packet.Name}: {window}");
        }
    }

    private static IEnumerable<PropertyInfo> Unbounded(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(static p => p.GetCustomAttribute<SerializeOrderAttribute>() is not null)
            .Where(static p => p.PropertyType == typeof(string) || p.PropertyType.IsArray)
            .OrderBy(static p => p.GetCustomAttribute<SerializeOrderAttribute>()!.Order);

    // A packet with every text and list empty: within every bound.
    private static object Blank(Type packet)
    {
        object instance = Activator.CreateInstance(packet)!;
        foreach (PropertyInfo property in Unbounded(packet))
        {
            property.SetValue(
                instance,
                property.PropertyType == typeof(string) ? string.Empty : Array.CreateInstance(property.PropertyType.GetElementType()!, 0));
        }

        return instance;
    }

    private static bool Takes(Type packet, PropertyInfo property, object? value)
    {
        object instance = Blank(packet);
        property.SetValue(instance, value);
        bool valid = ((IPacketValidatable)instance).Validate(out string? reason);
        Assert.Equal(valid, reason is null);
        return valid;
    }

    private static string Probe(Type packet, PropertyInfo property)
    {
        Assert.False(Takes(packet, property, null), $"{packet.Name}.{property.Name} takes null.");
        int max = Bound(packet, "Max" + property.Name);
        if (property.PropertyType == typeof(string))
        {
            Assert.True(Takes(packet, property, new string('a', max)), $"{packet.Name}.{property.Name} refuses its maximum.");
            Assert.False(Takes(packet, property, new string('a', max + 1)), $"{packet.Name}.{property.Name} takes one above.");
            return Number(max) + (Takes(packet, property, new string(Wide, max)) ? " characters" : " bytes");
        }

        Type element = property.PropertyType.GetElementType()!;
        Assert.True(Takes(packet, property, Filled(element, max, Item(element))), $"{packet.Name}.{property.Name} refuses its maximum.");
        Assert.False(Takes(packet, property, Filled(element, max + 1, Item(element))), $"{packet.Name}.{property.Name} takes one above.");
        if (!element.IsValueType)
        {
            Assert.False(Takes(packet, property, Filled(element, 1, null)), $"{packet.Name}.{property.Name} takes a null entry.");
        }

        if (element != typeof(string))
        {
            return Number(max) + " entries";
        }

        int length = Bound(packet, "Max" + property.Name + "ItemLength");
        Assert.True(Takes(packet, property, Filled(element, max, new string('a', length))), $"{packet.Name}.{property.Name} refuses its longest entries.");
        Assert.False(Takes(packet, property, Filled(element, 1, new string('a', length + 1))), $"{packet.Name}.{property.Name} takes a longer entry.");
        return $"{Number(max)} entries of {Number(length)}" + (Takes(packet, property, Filled(element, 1, new string(Wide, length))) ? " characters" : " bytes");
    }

    private static int Bound(Type packet, string name)
    {
        FieldInfo? field = packet.GetField(name, BindingFlags.Public | BindingFlags.Static);
        Assert.True(field is { IsLiteral: true }, $"{packet.Name} has no public const {name}.");
        return (int)field!.GetRawConstantValue()!;
    }

    // A string has no public constructor without arguments.
    private static object? Item(Type element) => element == typeof(string) ? string.Empty : Activator.CreateInstance(element);

    private static Array Filled(Type element, int count, object? item)
    {
        Array array = Array.CreateInstance(element, count);
        for (int i = 0; i < count; i++)
        {
            array.SetValue(item, i);
        }

        return array;
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static void Check(List<string> found)
    {
        string path = Path.Combine(RepositoryPaths.Root, "tests", "contracts", "Carbon.Contracts.Tests", "c2s-bounds.v1.txt");
        if (Environment.GetEnvironmentVariable("CARBON_WRITE_WIRE_GOLDEN") == "1")
        {
            File.WriteAllText(path, string.Join('\n', found) + '\n');
        }

        Assert.Equal(File.Exists(path) ? File.ReadAllLines(path) : [], found);
    }
}
