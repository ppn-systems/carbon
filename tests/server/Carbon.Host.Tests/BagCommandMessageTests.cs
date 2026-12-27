// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The order in which a command of the bag tells its slots.</summary>
public sealed class BagCommandMessageTests
{
    private const ulong ConnectionId = 3UL;

    [Fact]
    public void Split_IntoALowerSlot_TellsTheSourceFirst()
    {
        RecordingOutboundSink sink = new();
        AuthoritativeWorld world = TestWorld.Create(sink, d => d with { WorldSeed = 0UL });
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        bag.SetSlot(5, new ItemSlot(StarterGameCatalog.WoodLog, 10));
        CharacterRecord record = new(
            Guid.NewGuid(), Guid.NewGuid(), "Sorter", 100UL, default, world.DefaultSpawnWorldPosition.X,
            world.DefaultSpawnWorldPosition.Y, 100f, 100f, 0, InventoryBinaryCodec.Serialize(bag), ManualClock.DefaultStart,
            Flags: CharacterTraits.StarterLoadoutGranted);
        world.TryEnterWorld(ConnectionId, record).Status.Should().Be(OpStatus.Ok);
        world.StepFixedTick();
        sink.SlotChanges.Clear();

        world.TrySplitInventorySlot(ConnectionId, 5, 1, 4).Should().Be(OpStatus.Ok);
        world.StepFixedTick();

        sink.SlotChanges.Select(c => (c.SlotIndex, c.Quantity)).Should().Equal((5, 6), (1, 4));
    }
}
