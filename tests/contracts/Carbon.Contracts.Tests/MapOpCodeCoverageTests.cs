// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.C2S;
using Carbon.Contracts.Maps.S2C;
using Nalix.Abstractions.Networking.Packets;
using Xunit;

namespace Carbon.Contracts.Tests;

public sealed class MapOpCodeCoverageTests
{
    private const ushort MapRangeStart = 0x1100;
    private const ushort MapRangeEnd = 0x11FF;

    [Fact]
    public void MapPackets_EveryPacket_DeclaresOpCodeInsideMapRange()
    {
        foreach ((Type type, ushort opCode) in PacketOpCodes(typeof(MapOpCode).Assembly))
        {
            Assert.True(
                opCode is >= MapRangeStart and <= MapRangeEnd,
                $"{type.Name} uses 0x{opCode:X4}, outside the Map band 0x{MapRangeStart:X4}-0x{MapRangeEnd:X4}.");
        }
    }

    [Fact]
    public void AllPackets_OpCodes_AreUnique()
    {
        List<(Type Type, ushort OpCode)> all =
        [
            .. PacketOpCodes(typeof(MapOpCode).Assembly),
            .. PacketOpCodes(typeof(SharedOpCode).Assembly),
        ];

        IGrouping<ushort, (Type Type, ushort OpCode)>? duplicate = all.GroupBy(p => p.OpCode).FirstOrDefault(g => g.Count() > 1);
        Assert.True(duplicate is null, $"Duplicate opcode 0x{duplicate?.Key:X4}: {string.Join(", ", duplicate?.Select(p => p.Type.Name) ?? [])}");
    }

    [Fact]
    public void MapOpCode_EveryConstant_IsUsedByExactlyOnePacket()
    {
        HashSet<ushort> used = [.. PacketOpCodes(typeof(MapOpCode).Assembly).Select(p => p.OpCode)];
        IEnumerable<ushort> constants = typeof(MapOpCode)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(f => (ushort)f.GetValue(null)!);

        Assert.All(constants, c => Assert.Contains(c, used));
    }

    [Fact]
    public void MapChunkDelta_RoundTrip_PreservesArrays()
    {
        using MapChunkDelta original = new()
        {
            ChunkX = -3,
            ChunkY = 7,
            Revision = 42,
            TileIndices = new ushort[] { 1, 1023 },
            TileBiomes = new byte[] { 2, 5 },
            TileHeightLevels = new byte[] { 0, 2 },
            TileVariants = new byte[] { 3, 1 },
            TileTraits = new byte[] { (byte)MapTileTraits.Solid, 0 },
            PropIndices = new ushort[] { 17 },
            PropDurabilities = new float[] { 12.5f },
            PropDestroyed = new bool[] { true },
            StructureIndices = new ushort[] { 42, 43 },
            StructureTypes = new byte[] { 1, 3 },
            StructureDurabilities = new float[] { 150f, 100f },
            StructureDoorStates = new byte[] { 0, 1 },
            StructureConnectivities = new byte[] { 2, 0 },
            SiteIndices = new ushort[] { 5 },
            SiteTypes = new byte[] { 11 },
            SiteRotations = new byte[] { 1 },
            SiteStages = new byte[] { 2 },
            SiteSizes = "!"u8.ToArray(),
            SiteWorkDone = new float[] { 37.5f },
            SiteOwnerIds = new ulong[] { ulong.MaxValue },
            RecordIndices = new ushort[] { 42 },
            RecordOwnerIds = new ulong[] { 9 },
            RecordAnchorOffsets = new byte[] { 0x10 },
            RecordRotations = new byte[] { 3 },
            RecordFloorsBeneath = new byte[] { 5 },
            PropGrowthStages = new byte[] { 1 },
            PlantedIndices = new ushort[] { 300 },
            PlantedTypes = new byte[] { 5 },
        };

        byte[] bytes = original.Serialize();
        using MapChunkDelta copy = MapChunkDelta.Deserialize(bytes);

        Assert.Equal(original.ChunkX, copy.ChunkX);
        Assert.Equal(original.ChunkY, copy.ChunkY);
        Assert.Equal(original.Revision, copy.Revision);
        Assert.Equal(original.TileIndices.ToArray(), copy.TileIndices.ToArray());
        Assert.Equal(original.TileTraits.ToArray(), copy.TileTraits.ToArray());
        Assert.Equal(original.PropDurabilities.ToArray(), copy.PropDurabilities.ToArray());
        Assert.Equal(original.PropDestroyed.ToArray(), copy.PropDestroyed.ToArray());
        Assert.Equal(original.PropGrowthStages.ToArray(), copy.PropGrowthStages.ToArray());
        Assert.Equal(original.PlantedIndices.ToArray(), copy.PlantedIndices.ToArray());
        Assert.Equal(original.PlantedTypes.ToArray(), copy.PlantedTypes.ToArray());
        Assert.Equal(original.StructureIndices.ToArray(), copy.StructureIndices.ToArray());
        Assert.Equal(original.StructureTypes.ToArray(), copy.StructureTypes.ToArray());
        Assert.Equal(original.StructureDurabilities.ToArray(), copy.StructureDurabilities.ToArray());
        Assert.Equal(original.StructureDoorStates.ToArray(), copy.StructureDoorStates.ToArray());
        Assert.Equal(original.StructureConnectivities.ToArray(), copy.StructureConnectivities.ToArray());
        Assert.Equal(original.SiteIndices.ToArray(), copy.SiteIndices.ToArray());
        Assert.Equal(original.SiteTypes.ToArray(), copy.SiteTypes.ToArray());
        Assert.Equal(original.SiteRotations.ToArray(), copy.SiteRotations.ToArray());
        Assert.Equal(original.SiteStages.ToArray(), copy.SiteStages.ToArray());
        Assert.Equal(original.SiteSizes.ToArray(), copy.SiteSizes.ToArray());
        Assert.Equal(original.SiteWorkDone.ToArray(), copy.SiteWorkDone.ToArray());
        Assert.Equal(original.SiteOwnerIds.ToArray(), copy.SiteOwnerIds.ToArray());
        Assert.Equal(original.RecordIndices.ToArray(), copy.RecordIndices.ToArray());
        Assert.Equal(original.RecordOwnerIds.ToArray(), copy.RecordOwnerIds.ToArray());
        Assert.Equal(original.RecordAnchorOffsets.ToArray(), copy.RecordAnchorOffsets.ToArray());
        Assert.Equal(original.RecordRotations.ToArray(), copy.RecordRotations.ToArray());
        Assert.Equal(original.RecordFloorsBeneath.ToArray(), copy.RecordFloorsBeneath.ToArray());
    }

    [Fact]
    public void LightningWarning_RoundTrip_PreservesFields()
    {
        using LightningWarning original = new() { X = -96.5f, Y = 4096.25f, StrikeTick = ulong.MaxValue - 1 };

        using LightningWarning copy = LightningWarning.Deserialize(original.Serialize());

        Assert.Equal(original.X, copy.X);
        Assert.Equal(original.Y, copy.Y);
        Assert.Equal(original.StrikeTick, copy.StrikeTick);
    }

    [Fact]
    public void WorldBossStatus_RoundTrip_PreservesFields()
    {
        using WorldBossStatus original = new()
        {
            Phase = WorldBossPhase.Active,
            Species = 140,
            X = -96.5f,
            Y = 4096.25f,
            TimeLeftMs = 1_200_000U,
            HealthPermille = 999,
            DamagePermille = 12,
            Hits = 34,
            NearSeconds = 56,
            Qualified = true,
            Gold = long.MaxValue - 1,
            Items = 7,
        };

        using WorldBossStatus copy = WorldBossStatus.Deserialize(original.Serialize());

        Assert.Equal(
            (original.Phase, original.Species, original.X, original.Y, original.TimeLeftMs, original.HealthPermille),
            (copy.Phase, copy.Species, copy.X, copy.Y, copy.TimeLeftMs, copy.HealthPermille));
        Assert.Equal(
            (original.DamagePermille, original.Hits, original.NearSeconds, original.Qualified, original.Gold, original.Items),
            (copy.DamagePermille, copy.Hits, copy.NearSeconds, copy.Qualified, copy.Gold, copy.Items));
    }

    [Fact]
    public void MapStructurePlace_RoundTrip_PreservesFields()
    {
        using MapStructurePlace original = new() { TileX = -100, TileY = 250, StructureType = 3 };

        using MapStructurePlace copy = MapStructurePlace.Deserialize(original.Serialize());

        Assert.Equal(original.TileX, copy.TileX);
        Assert.Equal(original.TileY, copy.TileY);
        Assert.Equal(original.StructureType, copy.StructureType);
    }

    [Fact]
    public void MapConstructionChanged_RoundTrip_PreservesFields()
    {
        using MapConstructionChanged original = new()
        {
            TileX = -40,
            TileY = 77,
            StructureType = 11,
            Rotation = 1,
            Stage = 2,
            Size = 0x21,
            Progress = 0.4f,
            IsDeconstruction = true,
        };

        using MapConstructionChanged copy = MapConstructionChanged.Deserialize(original.Serialize());

        Assert.Equal(original.TileX, copy.TileX);
        Assert.Equal(original.TileY, copy.TileY);
        Assert.Equal(original.StructureType, copy.StructureType);
        Assert.Equal(original.Rotation, copy.Rotation);
        Assert.Equal(original.Stage, copy.Stage);
        Assert.Equal(original.Size, copy.Size);
        Assert.Equal(original.Progress, copy.Progress);
        Assert.Equal(original.IsDeconstruction, copy.IsDeconstruction);
    }

    private static IEnumerable<(Type Type, ushort OpCode)> PacketOpCodes(Assembly assembly) =>
        assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IPacketStaticOpcode).IsAssignableFrom(t))
            .Select(t => (t, (ushort)t.GetProperty("StaticOpCode", BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!));
}
