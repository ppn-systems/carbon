// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Caverns;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Underworld;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>The shaft of a mine (ADR-227 D1): where it stands, the way to it and the one answer both worlds ask.</summary>
[Collection(GenerationAllocationGroup.Name)]
public sealed class DeepShaftTests
{
    private static readonly ulong[] s_seeds = [1337UL, 4242UL, 987654321UL, 7UL];

    [Fact]
    public void Choose_OverManyMines_GivesEveryOneAShaftFarInClearAndWithFloorRound()
    {
        int mines = 0;
        foreach ((ulong seed, DeepShaftMine mine) in DeepShaftMine.Sample(reach: 3, s_seeds))
        {
            mines++;
            DeepShaftPlace.TryChoose(seed, mine.Site, mine.Floor, mine.Reserved, out (int X, int Y) shaft)
                .Should().BeTrue("every mine has one shaft");

            int[] steps = mine.Walk([]);
            int farthest = 0;
            foreach (int step in steps)
            {
                farthest = Math.Max(farthest, step);
            }

            At(steps, shaft.X, shaft.Y).Should().BeGreaterThanOrEqualTo(farthest * DeepShaftPlace.FarPercent / 100);
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    At(steps, shaft.X + dx, shaft.Y + dy).Should().BeGreaterThanOrEqualTo(0, "floor lies all round it");
                }
            }

            foreach ((int x, int y) in PlacesOf(mine))
            {
                int apart = ((x - shaft.X) * (x - shaft.X)) + ((y - shaft.Y) * (y - shaft.Y));
                apart.Should().BeGreaterThanOrEqualTo(DeepShaftPlace.ClearTiles * DeepShaftPlace.ClearTiles);
            }
        }

        mines.Should().BeGreaterThan(60);
    }

    [Fact]
    public void Clear_OverManyMines_LetsOneWalkFromTheLadderToTheShaft()
    {
        int plugged = 0;
        foreach ((ulong seed, DeepShaftMine mine) in DeepShaftMine.Sample(reach: 3, s_seeds))
        {
            DeepShaftPlace.TryChoose(seed, mine.Site, mine.Floor, mine.Reserved, out (int X, int Y) shaft).Should().BeTrue();
            plugged += At(mine.Walk(mine.Props), shaft.X, shaft.Y) < 0 ? 1 : 0;
            List<CavernPropEntry> cleared = [.. mine.Props];

            List<(int X, int Y)> way = DeepShaftWay.Clear(
                mine.Floor, MineCatalog.Shipped, mine.Site, mine.Reserved, DeepShaftMine.TileSize, cleared, shaft);

            At(mine.Walk(cleared), shaft.X, shaft.Y).Should().BeGreaterThan(0, "the way in mine {0} is clear", mine.Site);
            way[0].Should().Be(shaft);
            cleared.Should().BeSubsetOf(mine.Props, "clearing only takes away");
            cleared.FindAll(IsMass).Count.Should().Be(mine.Props.FindAll(IsMass).Count, "the motherlode is gone round");
        }

        plugged.Should().BeGreaterThan(0, "a sample in which nothing was ever in the way would prove nothing");
    }

    [Fact]
    public void Survey_OfACell_TellsTheSameShaftAsTheChoiceBeforeAndAfterTheWayIsCleared()
    {
        foreach ((ulong seed, DeepShaftMine mine) in DeepShaftMine.Sample(reach: 1, s_seeds))
        {
            DeepShaftPlace.TryChoose(seed, mine.Site, mine.Floor, mine.Reserved, out (int X, int Y) shaft).Should().BeTrue();

            DeepShaftSite told = DeepShaftSurvey.Of(seed, mine.Site, DeepShaftMine.TileSize, MineCatalog.Shipped);

            told.Should().Be(new DeepShaftSite(
                true,
                mine.Site.TileX + shaft.X - CavernPocketPlan.HalfExtent,
                mine.Site.TileY + shaft.Y - CavernPocketPlan.HalfExtent));
        }
    }

    [Fact]
    public void Resolver_AskedAgain_FindsEachCellOnceAndAllocatesNothing()
    {
        ProceduralWorldGenerator surface = new(1337UL);
        int found = 0;
        DeepShaftResolver shafts = new(surface.Caves, site =>
        {
            found++;
            return new DeepShaftSite(true, site.TileX, site.TileY);
        });
        int mines = 0;
        for (int cell = 0; cell < 8; cell++)
        {
            shafts.GetCell(cell, 0).Exists.Should().Be(surface.Caves.GetCell(cell, 0).Exists);
            mines += surface.Caves.GetCell(cell, 0).Exists ? 1 : 0;
        }

        AllocationResult window = AllocationProbe.Measure(8, warmupIterations: 16, i => _ = shafts.GetCell(i % 8, 0));

        window.Bytes.Should().Be(0);
        found.Should().Be(mines);
    }

    private static bool IsMass(CavernPropEntry entry) => entry.Prop.Type == MapPropKind.Motherlode;

    private static int At(int[] steps, int x, int y) => steps[(y * CavernPocketPlan.GridSize) + x];

    private static IEnumerable<(int X, int Y)> PlacesOf(DeepShaftMine mine)
    {
        foreach ((int X, int Y) cache in mine.Reserved.Caches)
        {
            yield return cache;
        }

        if (mine.Reserved.Motherlode is { } mass)
        {
            yield return mass;
        }

        if (mine.Reserved.Hall is GrandHallSites hall)
        {
            yield return DeepShaftFloor.Local(mine.Site, hall.BossTile);
            yield return DeepShaftFloor.Local(mine.Site, hall.ChestTile);
        }
    }
}
