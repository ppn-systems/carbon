// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;
using Carbon.Creatures.Spawning;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Creatures.Tests;

/// <summary>Looking for the lairs of a cell ahead of the players moves none of them (ADR-032 D15, ADR-048, ADR-114).</summary>
public sealed class LairsAheadTests
{
    private const ulong Seed = 1337UL;
    private const int Cells = 5;
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(120);

    [Fact]
    public void TryGetLair_PreparedAhead_AnswersAsAWorldThatWasNot()
    {
        ProceduralWorldGenerator generator = new(Seed);
        List<ILairSource> prepared = SourcesOf(generator);
        foreach (ILairSource source in prepared)
        {
            ForEachCell((x, y) => source.Prepare(x, y));
        }

        SpinWait.SpinUntil(() => generator.Sites.IsIdle, s_timeout).Should().BeTrue("the background work settles");
        List<ILairSource> cold = SourcesOf(new ProceduralWorldGenerator(Seed));

        List<Vector2?> ahead = [.. prepared.SelectMany(LairsOf)];
        List<Vector2?> asked = [.. cold.SelectMany(LairsOf)];

        ahead.Should().Equal(asked);
        ahead.Should().Contain(lair => lair != null, "some of these cells hold a lair");
    }

    private static List<ILairSource> SourcesOf(ProceduralWorldGenerator generator)
    {
        ChunkWorld2D world = new(generator, 32f);
        return
        [
            new ChunkWorldLairSource(world, lairChance: 1f),
            .. CreatureTestData.LoadSpawning().LandBossLairs.Select(lairs => new LandBossLairSource(world, lairs)),
        ];
    }

    private static List<Vector2?> LairsOf(ILairSource source)
    {
        List<Vector2?> found = [];
        ForEachCell((x, y) => found.Add(source.TryGetLair(x, y, out Vector2 anchor) ? anchor : null));
        return found;
    }

    private static void ForEachCell(Action<int, int> visit)
    {
        for (int y = 0; y < Cells; y++)
        {
            for (int x = -1; x < Cells - 1; x++)
            {
                visit(x, y - 3);
            }
        }
    }
}
