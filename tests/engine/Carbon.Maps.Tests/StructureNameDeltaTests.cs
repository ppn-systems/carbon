// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Storage;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>What format 3 of a chunk row added (ADR-126): structure names and the fill time of a chest.</summary>
public sealed class StructureNameDeltaTests
{
    [Fact]
    public void NamesAndChestFillTimes_SurviveARoundTrip()
    {
        ChunkDelta delta = new(3, -4);
        delta.Contents.SetStructureName(5, 6, "farm2");
        ChestState chest = new() { FilledAtUnixMs = 1_772_366_400_000L };
        chest.SetSlot(0, new StoredItemSlot(362, 1));
        delta.Contents.SetChest(4, 9, chest);

        ChunkDelta loaded = ChunkDeltaCodec.Deserialize(
            ChunkDeltaCodec.Serialize(delta, currentTick: 0UL), currentTick: 0UL, TestStructures.Shipped);

        loaded.Contents.StructureNameAt(5, 6).Should().Be("farm2");
        loaded.Contents.StructureNameAt(6, 5).Should().BeEmpty();
        loaded.Contents.TryGetChest(4, 9, out ChestState? read).Should().BeTrue();
        read!.FilledAtUnixMs.Should().Be(1_772_366_400_000L);
    }
}
