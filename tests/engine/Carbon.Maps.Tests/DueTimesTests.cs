// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using Carbon.Maps.Generators;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Maps.Streaming;
using Carbon.Maps.Streaming.Changes;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>Which edited chunks have something due, without asking each of them.</summary>
public sealed class DueTimesTests
{
    private static readonly PropRegrowthRules s_rules = PropRegrowthRules.LoadEmbedded();

    [Fact]
    public void Next_OverManyChunks_FindsThoseDueAndNoOther()
    {
        DueTimes times = new();
        for (int slot = 0; slot < 1000; slot++)
        {
            times.Set(slot, slot % 100 == 7 ? 50UL : DueTimes.Never);
        }

        times.Expect(3, 40UL);
        times.Expect(107, 90UL);

        Due(times, 39UL).Should().BeEmpty();
        Due(times, 40UL).Should().Equal(3);
        Due(times, 50UL).Should().Equal(3, 7, 107, 207, 307, 407, 507, 607, 707, 807, 907);
    }

    [Fact]
    public void ProcessPropRespawns_ADeltaThatReplacedAnother_ComesBackAtItsOwnTime()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        world.ImportDelta(Felled(4, 5, 100UL)).Should().BeTrue();
        world.ImportDelta(Felled(4, 5, 300UL)).Should().BeTrue();

        Regrow(world, 299UL).Should().Be(0);
        Regrow(world, 300UL).Should().Be(1);
        Regrow(world, 400UL).Should().Be(0);
    }

    [Fact]
    public void ProcessPropRespawns_SeveralChunksDue_GoesThroughThemInTheOrderOfTheStore()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        for (int i = 0; i < 40; i++)
        {
            world.ImportDelta(Felled(i * 7 % 40, i, i % 3 == 0 ? 900UL : 100UL)).Should().BeTrue();
        }

        List<(int TileX, int TileY, uint Revision, float Durability, TreeGrowthStage Stage)> back = [];
        int count = world.PropEdits.Regrowth.ProcessPropRespawns(100UL, s_rules, 30, null, null, back);

        count.Should().Be(26);
        List<(int, int)> stillWaiting = [];
        List<(int, int)> expected = [];
        foreach (ChunkDelta delta in world.Deltas)
        {
            (delta.Props.PendingRespawnCount > 0 ? stillWaiting : expected).Add((delta.ChunkX, delta.ChunkY));
        }

        stillWaiting.Should().HaveCount(14);
        back.Select(prop => (prop.TileX >> 5, prop.TileY >> 5)).Should().Equal(expected);
    }

    private static List<int> Due(DueTimes times, ulong now)
    {
        List<int> due = [];
        for (int slot = times.Next(0, now); slot >= 0; slot = times.Next(slot + 1, now))
        {
            due.Add(slot);
        }

        return due;
    }

    private static ChunkDelta Felled(int chunkX, int chunkY, ulong backAt)
    {
        ChunkDelta delta = new(chunkX, chunkY);
        PropDestructibility gone = MapProp.BaselineDestructibility(MapPropKind.OakTree) with { CurrentDurability = 0f, IsDestroyed = true };
        delta.Props.SetPropState(3, 4, gone, backAt, default);
        return delta;
    }

    private static int Regrow(ChunkWorld2D world, ulong tick) =>
        world.PropEdits.Regrowth.ProcessPropRespawns(tick, s_rules, 30, null, null, null);
}
