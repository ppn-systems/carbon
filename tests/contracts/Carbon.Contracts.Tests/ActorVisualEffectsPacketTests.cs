// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Contracts.Maps.Building.S2C;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>
/// ADR-067: <see cref="EntityEnteredViewEvent.VisualEffects"/>, <see cref="EntityDeltaBatchEvent.VisualEffects"/>, and
/// <see cref="MapStructureChangedEvent.IsDamaged"/> survive wire round-trips cleanly.
/// </summary>
public sealed class ActorVisualEffectsPacketTests
{
    [Fact]
    public void WireProtocol_Version_IsAtLeastOne() =>
        Assert.True(WireProtocol.Version >= 1);

    [Fact]
    public void EntityEnteredViewEvent_AndDeltaBatch_RoundTrip_PreservesVisualEffectMasks()
    {
        ushort expectedMask = (ushort)(ActorVisualEffectMask.Slimed | ActorVisualEffectMask.WarHaste | ActorVisualEffectMask.RareSlimedTrait);
        using EntityEnteredViewEvent spawn = new() { NetworkId = 42UL, VisualEffects = expectedMask };
        using EntityEnteredViewEvent spawnCopy = EntityEnteredViewEvent.Deserialize(spawn.Serialize());
        Assert.Equal(expectedMask, spawnCopy.VisualEffects);

        using EntityDeltaBatchEvent batch = new()
        {
            ServerTick = 10UL,
            NetworkIds = new[] { 42UL, 43UL },
            PositionsX = new[] { 10f, 20f },
            PositionsY = new[] { 30f, 40f },
            VelocitiesX = new[] { 0f, 1f },
            VelocitiesY = new[] { 0f, -1f },
            CurrentHealths = new[] { 50f, 100f },
            VisualEffects = new[] { expectedMask, (ushort)ActorVisualEffectMask.Burning },
        };
        using EntityDeltaBatchEvent batchCopy = EntityDeltaBatchEvent.Deserialize(batch.Serialize());
        ushort[] expectedEffects = [expectedMask, (ushort)ActorVisualEffectMask.Burning];
        Assert.Equal(expectedEffects, batchCopy.VisualEffects.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MapStructureChangedEvent_RoundTrip_PreservesIsDamaged(bool damaged)
    {
        using MapStructureChangedEvent pkt = new()
        {
            TileX = 12,
            TileY = -5,
            StructureType = damaged ? (byte)0 : (byte)1,
            DoorState = 0,
            IsDamaged = damaged,
        };
        using MapStructureChangedEvent copy = MapStructureChangedEvent.Deserialize(pkt.Serialize());
        Assert.Equal(12, copy.TileX);
        Assert.Equal(-5, copy.TileY);
        Assert.Equal(damaged, copy.IsDamaged);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MapStructureChangedEvent_RoundTrip_PreservesNoRoof(bool marked)
    {
        using MapStructureChangedEvent pkt = new() { TileX = 3, TileY = 7, NoRoof = marked };
        using MapStructureChangedEvent copy = MapStructureChangedEvent.Deserialize(pkt.Serialize());
        Assert.Equal(marked, copy.NoRoof);
    }
}
