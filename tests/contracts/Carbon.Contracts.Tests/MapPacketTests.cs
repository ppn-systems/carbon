// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.WorldBosses;
using Carbon.Contracts.Adventures.WorldBosses.S2C;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Building.C2S;
using Carbon.Contracts.Maps.Building.S2C;
using Carbon.Contracts.Maps.Chunks.S2C;
using Carbon.Contracts.Maps.Environment.S2C;
using Xunit;

namespace Carbon.Contracts.Tests;

public sealed class MapPacketTests
{
    [Fact]
    public void FetchMapChunkReply_RoundTrip_PreservesArrays()
    {
        using FetchMapChunkReply original = new()
        {
            ChunkX = -3,
            ChunkY = 7,
            Revision = 42,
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
        using FetchMapChunkReply copy = FetchMapChunkReply.Deserialize(bytes);

        Assert.Equal(original.ChunkX, copy.ChunkX);
        Assert.Equal(original.ChunkY, copy.ChunkY);
        Assert.Equal(original.Revision, copy.Revision);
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
    public void LightningWarningEvent_RoundTrip_PreservesFields()
    {
        using LightningWarningEvent original = new() { X = -96.5f, Y = 4096.25f, StrikeTick = ulong.MaxValue - 1 };

        using LightningWarningEvent copy = LightningWarningEvent.Deserialize(original.Serialize());

        Assert.Equal(original.X, copy.X);
        Assert.Equal(original.Y, copy.Y);
        Assert.Equal(original.StrikeTick, copy.StrikeTick);
    }

    [Fact]
    public void WorldBossChangedEvent_RoundTrip_PreservesFields()
    {
        using WorldBossChangedEvent original = new()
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

        using WorldBossChangedEvent copy = WorldBossChangedEvent.Deserialize(original.Serialize());

        Assert.Equal(
            (original.Phase, original.Species, original.X, original.Y, original.TimeLeftMs, original.HealthPermille),
            (copy.Phase, copy.Species, copy.X, copy.Y, copy.TimeLeftMs, copy.HealthPermille));
        Assert.Equal(
            (original.DamagePermille, original.Hits, original.NearSeconds, original.Qualified, original.Gold, original.Items),
            (copy.DamagePermille, copy.Hits, copy.NearSeconds, copy.Qualified, copy.Gold, copy.Items));
    }

    [Fact]
    public void PlaceStructure_RoundTrip_PreservesFields()
    {
        using PlaceStructure original = new() { TileX = -100, TileY = 250, StructureType = StructureKind.WoodDoor };

        using PlaceStructure copy = PlaceStructure.Deserialize(original.Serialize());

        Assert.Equal(original.TileX, copy.TileX);
        Assert.Equal(original.TileY, copy.TileY);
        Assert.Equal(original.StructureType, copy.StructureType);
    }

    [Fact]
    public void MapConstructionChangedEvent_RoundTrip_PreservesFields()
    {
        using MapConstructionChangedEvent original = new()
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

        using MapConstructionChangedEvent copy = MapConstructionChangedEvent.Deserialize(original.Serialize());

        Assert.Equal(original.TileX, copy.TileX);
        Assert.Equal(original.TileY, copy.TileY);
        Assert.Equal(original.StructureType, copy.StructureType);
        Assert.Equal(original.Rotation, copy.Rotation);
        Assert.Equal(original.Stage, copy.Stage);
        Assert.Equal(original.Size, copy.Size);
        Assert.Equal(original.Progress, copy.Progress);
        Assert.Equal(original.IsDeconstruction, copy.IsDeconstruction);
    }
}
