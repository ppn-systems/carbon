// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Defence;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>The defence state a chunk saves (ADR-096 D8): broken structures and guard post marks.</summary>
public sealed class DefenceDeltaCodecTests
{
    [Fact]
    public void Serialize_RuinsAndMarks_ComeBackUnchanged()
    {
        ChunkDelta delta = new(3, -4);
        FurnaceState furnace = new() { InputItemId = 7, InputCount = 12 };
        DefenceRuin ruin = new(StructureKind.Furnace, StructureRotation.East, 42UL, new Footprint(101, -122, 2, 1), [new(StructureKind.WoodFloor, 9UL), new(StructureKind.StoneFloor, 0UL)], furnace);
        DefenceMark mark = new(42UL, Guid.NewGuid(), IsActive: false, IsHornOwed: true, CooldownUntilTick: 900UL);
        delta.Battle.SetRuin(5, 6, ruin);
        delta.Battle.SetDefenceMark(8, 9, in mark);
        delta.Battle.SetDefenceMark(8, 9, mark with { OwnerId = 43UL });

        ChunkDelta loaded = ChunkDeltaCodec.Deserialize(ChunkDeltaCodec.Serialize(delta, currentTick: 100UL), currentTick: 0UL, TestStructures.Shipped);

        loaded.Battle.Ruins.Should().ContainSingle();
        loaded.Battle.DefenceMarks.Should().HaveCount(2, "two owners' marks on one tile are both kept");
        DefenceRuin back = loaded.Battle.Ruins[(6 * Data.Chunk2D.Size) + 5];
        back.Should().BeEquivalentTo(ruin);
        DefenceMark kept = loaded.Battle.DefenceMarks[((9 * Data.Chunk2D.Size) + 8, 42UL)];
        kept.Should().Be(mark with { CooldownUntilTick = 800UL }, "a cooldown counts the time left, so it survives a clock that starts again");
    }

    [Fact]
    public void IsEmpty_WithOnlyARuinOrAMark_IsFalse()
    {
        ChunkDelta ruined = new(0, 0);
        ruined.Battle.SetRuin(1, 1, new DefenceRuin(StructureKind.WoodWall, StructureRotation.North, 1UL, Footprint.Tile(1, 1), [default], default));
        ChunkDelta marked = new(0, 0);
        marked.Battle.SetDefenceMark(1, 1, new DefenceMark(1UL, Guid.NewGuid(), IsActive: true, IsHornOwed: false, 0UL));

        ruined.IsEmpty.Should().BeFalse("a broken structure must be saved even when nothing else changed");
        marked.IsEmpty.Should().BeFalse();
    }
}
