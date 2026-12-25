// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Rift;
using Carbon.Maps.Tower;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>ADR-134: one rule holds the places of a tower arena and of a rift room, and a boss is not born on anybody.</summary>
public sealed class ArenaPlacesTests
{
    [Fact]
    public void Entry_IsTheSameTileForTowerAndRift()
    {
        (int ox, int oy) = TowerArenaLayout.GetOrigin(5);
        TowerArenaLayout.GetEntryTile(5).Should().Be((ox + ArenaPlaces.Entry.X, oy + ArenaPlaces.Entry.Y));
        (int rx, int ry) = RiftArenaLayout.GetOrigin(2, 1);
        RiftArenaLayout.GetEntryTile(2, 1, 2).Should().Be((rx + ArenaPlaces.Entry.X, ry + ArenaPlaces.Entry.Y));
    }

    [Fact]
    public void BossTile_PartyAtTheEntry_TakesTheFirstPlace()
    {
        Vector2[] party = [Centre(8, 17), Centre(9, 17), Centre(10, 17), Centre(11, 17)];

        ArenaPlaces.BossTile(party).Should().Be(ArenaPlaces.BossPlace(0));
    }

    [Fact]
    public void BossTile_SomebodyOnAPlace_TakesTheNextOneThatIsClear()
    {
        (int x, int y) = ArenaPlaces.BossPlace(0);

        ArenaPlaces.BossTile([Centre(x, y)]).Should().Be(ArenaPlaces.BossPlace(1));
    }

    [Fact]
    public void BossTile_WhileAPlaceIsFree_IsNeverWithinTheClearanceOfAnybody()
    {
        Random random = new(7);
        for (int run = 0; run < 5_000; run++)
        {
            Vector2[] people = new Vector2[1 + random.Next(4)];
            for (int i = 0; i < people.Length; i++)
            {
                people[i] = new Vector2(random.NextSingle() * TowerArenaLayout.ArenaSize, random.NextSingle() * TowerArenaLayout.ArenaSize);
            }

            (int x, int y) = ArenaPlaces.BossTile(people);
            bool anyFree = false;
            for (int place = 0; place < ArenaPlaces.BossPlaceCount; place++)
            {
                anyFree |= Nearest(ArenaPlaces.BossPlace(place), people) >= ArenaPlaces.BossClearanceTiles;
            }

            if (anyFree)
            {
                Nearest((x, y), people).Should().BeGreaterThanOrEqualTo(ArenaPlaces.BossClearanceTiles);
            }
        }
    }

    [Fact]
    public void SpawnPoint_FillsRowsAcrossTheNorthHalf()
    {
        ArenaPlaces.SpawnPoint(0).Should().Be((2, 2));
        ArenaPlaces.SpawnPoint(4).Should().Be((18, 2));
        ArenaPlaces.SpawnPoint(5).Should().Be((2, 5));
        ArenaPlaces.SpawnPoint(15).Should().Be((2, 2));
    }

    private static Vector2 Centre(int x, int y) => new(x + 0.5f, y + 0.5f);

    private static float Nearest((int X, int Y) place, Vector2[] people)
    {
        float nearest = float.MaxValue;
        foreach (Vector2 person in people)
        {
            nearest = MathF.Min(nearest, Vector2.Distance(Centre(place.X, place.Y), person));
        }

        return nearest;
    }
}
