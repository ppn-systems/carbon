// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>
/// ADR-191 D2: each module has a band, each feature a block of it. A request is even, the packet that answers only it is
/// the request + 1, and everything else the server sends is in the upper half of the band.
/// </summary>
public sealed class ContractOpCodeTests
{
    private const int FeatureBlock = 0x20;

    private static readonly Dictionary<string, (ushort Start, int Width)> s_bands = new(StringComparer.Ordinal)
    {
        ["Common"] = (0x0100, 0x100),
        ["Config"] = (0x1000, 0x1000),
        ["Identity"] = (0x2000, 0x1000),
        ["Maps"] = (0x3000, 0x1000),
        ["Entities"] = (0x4000, 0x1000),
        ["Items"] = (0x5000, 0x1000),
        ["Adventures"] = (0x6000, 0x1000),
        ["Social"] = (0x7000, 0x1000),
    };

    private static IEnumerable<(Type Type, ushort OpCode, ushort Start, int Half)> Packets =>
        ContractAssemblies.Packets.Select(static t =>
        {
            (ushort start, int width) = s_bands[ContractAssemblies.ModuleOf(t)];
            return (t, ContractAssemblies.OpCodeOf(t), start, width / 2);
        });

    [Fact]
    public void OpCodes_ShouldStayInTheBandOfTheirModule() =>
        Assert.Empty(Packets
            .Where(static p => p.OpCode < p.Start || p.OpCode >= p.Start + (2 * p.Half))
            .Select(static p => $"{p.Type.Name} 0x{p.OpCode:X4}"));

    [Fact]
    public void Requests_ShouldBeEvenAndInTheLowerHalf() =>
        Assert.Empty(Packets
            .Where(static p => IsRequest(p.Type) && ((p.OpCode & 1) != 0 || p.OpCode >= p.Start + p.Half))
            .Select(static p => $"{p.Type.Name} 0x{p.OpCode:X4}"));

    [Fact]
    public void ServerPackets_ShouldFollowTheirRequestOrSitInTheUpperHalf()
    {
        Dictionary<ushort, string?> requests = Packets.Where(static p => IsRequest(p.Type))
            .ToDictionary(static p => p.OpCode, static p => FeatureOf(p.Type));

        Assert.Empty(Packets
            .Where(p => !IsRequest(p.Type) && p.OpCode < p.Start + p.Half)
            .Where(p => !requests.TryGetValue((ushort)(p.OpCode - 1), out string? feature) || feature != FeatureOf(p.Type))
            .Select(static p => $"{p.Type.Name} 0x{p.OpCode:X4}"));
    }

    [Fact]
    public void Features_ShouldNotShareABlock() =>
        Assert.Empty(Packets
            .Where(static p => FeatureOf(p.Type) is not null)
            .GroupBy(static p => (p.Start, Block: (p.OpCode - p.Start) % p.Half / FeatureBlock))
            .Where(static g => g.Select(static p => FeatureOf(p.Type)).Distinct().Count() > 1)
            .Select(static g => string.Join(", ", g.Select(static p => $"{p.Type.Name} 0x{p.OpCode:X4}"))));

    [Fact]
    public void Constants_ShouldBeUniqueAndEachBoundByOnePacket()
    {
        ushort[] constants =
        [
            .. ContractAssemblies.OpCodeClasses
                .SelectMany(static t => t.GetFields(BindingFlags.Public | BindingFlags.Static))
                .Where(static f => f.IsLiteral && f.FieldType == typeof(ushort))
                .Select(static f => (ushort)f.GetRawConstantValue()!)
                .Order(),
        ];

        Assert.Equal(constants.Distinct(), constants);
        Assert.Equal(constants, Packets.Select(static p => p.OpCode).Order());
    }

    private static bool IsRequest(Type packet) => packet.Namespace!.EndsWith(".C2S", StringComparison.Ordinal);

    /// <summary>Gets the feature's namespace, or nothing for a packet of a module's root.</summary>
    private static string? FeatureOf(Type packet) =>
        packet.Namespace![^4..] is ".C2S" or ".S2C" ? packet.Namespace[..^4] : null;
}
