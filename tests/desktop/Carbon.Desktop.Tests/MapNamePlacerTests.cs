// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Desktop.Hud.Minimap.WorldMap.Marks;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>One layout for marks and names (prompt 284 D6).</summary>
public sealed class MapNamePlacerTests
{
    private static readonly WorldMapPlot s_plot = new(new RectangleF(0f, 0f, 888f, 450f), default, default);

    [Theory]
    [InlineData(1f)]
    [InlineData(3f)]
    [InlineData(8f)]
    public void Place_CrowdedVillage_NoNameLiesOnAMarkOrAnotherName(float pixelsPerTile)
    {
        MapMarkList list = Village(pixelsPerTile);
        Vector2[] sizes = new Vector2[list.Marks.Length];
        System.Array.Fill(sizes, new Vector2(72f, 13f));
        RectangleF[] places = new RectangleF[list.Marks.Length];

        MapNamePlacer.Place(list.Marks, sizes, in s_plot, places);

        List<RectangleF> names = [];
        for (int i = 0; i < list.Marks.Length; i++)
        {
            if (places[i].Width > 0f)
            {
                foreach (MapMark mark in list.Marks.ToArray().Where(mark => mark.Kind != MapMarkKind.Actor))
                {
                    Overlap(places[i], mark.Box).Should().BeFalse($"name {i} lies on the mark at {mark.Position}");
                }

                names.ForEach(other => Overlap(places[i], other).Should().BeFalse($"name {i} lies on another name"));
                names.Add(places[i]);
            }
        }

        names.Should().NotBeEmpty();
    }

    [Fact]
    public void Place_VillageNameBetweenTwoPins_TakesAFreeSide()
    {
        // A pin right under the village sign and another right above it.
        MapMarkList list = new();
        list.Add(Mark(MapMarkKind.Village, MapMarkRank.Village, 400f, 200f, 16f, 11f, "River Village"));
        list.Add(Mark(MapMarkKind.Pin, MapMarkRank.Pin, 400f, 218f, 4.5f, 4.5f, null));
        list.Add(Mark(MapMarkKind.Pin, MapMarkRank.Pin, 400f, 178f, 9f, 9f, null));
        list.Order();
        RectangleF[] places = new RectangleF[list.Marks.Length];

        MapNamePlacer.Place(list.Marks, [new Vector2(72f, 13f), new Vector2(72f, 13f), new Vector2(72f, 13f)], in s_plot, places);

        int village = 2;
        list.Marks[village].Name.Should().Be("River Village");
        places[village].X.Should().BeGreaterThan(416f, "below and above are taken, so it goes to the right");
    }

    [Fact]
    public void Place_NoFreeSide_LeavesTheNameOut()
    {
        MapMarkList list = new();
        list.Add(Mark(MapMarkKind.Village, MapMarkRank.Village, 400f, 200f, 16f, 11f, "River Village"));
        foreach ((float x, float y) in new[] { (400f, 219f), (400f, 180f), (425f, 200f), (375f, 200f) })
        {
            list.Add(Mark(MapMarkKind.Pin, MapMarkRank.Pin, x, y, 6f, 6f, null));
        }

        list.Order();
        RectangleF[] places = new RectangleF[list.Marks.Length];
        Vector2[] sizes = new Vector2[list.Marks.Length];
        System.Array.Fill(sizes, new Vector2(72f, 13f));

        MapNamePlacer.Place(list.Marks, sizes, in s_plot, places);

        places[^1].Width.Should().Be(0f);
    }

    [Fact]
    public void A_monster_walking_under_a_name_does_not_move_it()
    {
        RectangleF alone = VillageName(monsterAt: null);

        for (float x = 360f; x <= 440f; x += 4f)
        {
            VillageName(new Vector2(x, 219f)).Should().Be(alone, "an actor passes under the name");
        }
    }

    [Fact]
    public void Order_PutsTheHigherRankLastAndKeepsEquals()
    {
        MapMarkList list = new();
        list.Add(Mark(MapMarkKind.Hero, MapMarkRank.Hero, 1f, 0f, 1f, 1f, null));
        list.Add(Mark(MapMarkKind.Actor, MapMarkRank.Monster, 2f, 0f, 1f, 1f, null));
        list.Add(Mark(MapMarkKind.Pin, MapMarkRank.Chosen, 3f, 0f, 1f, 1f, null));
        list.Add(Mark(MapMarkKind.Actor, MapMarkRank.Monster, 4f, 0f, 1f, 1f, null));

        list.Order();

        list.Marks[0].Position.X.Should().Be(2f);
        list.Marks[1].Position.X.Should().Be(4f);
        list.Marks[2].Kind.Should().Be(MapMarkKind.Pin);
        list.Marks[3].Kind.Should().Be(MapMarkKind.Hero);
    }

    private static RectangleF VillageName(Vector2? monsterAt)
    {
        MapMarkList list = new();
        list.Add(Mark(MapMarkKind.Village, MapMarkRank.Village, 400f, 200f, 16f, 11f, "River Village"));
        if (monsterAt is { } at)
        {
            list.Add(Mark(MapMarkKind.Actor, MapMarkRank.Monster, at.X, at.Y, 6f, 6f, null));
        }

        list.Order();
        RectangleF[] places = new RectangleF[list.Marks.Length];
        Vector2[] sizes = new Vector2[list.Marks.Length];
        System.Array.Fill(sizes, new Vector2(72f, 13f));
        MapNamePlacer.Place(list.Marks, sizes, in s_plot, places);
        return places[^1];
    }

    // A village sign with its traders, two pins, the death cross, a party member and the hero in a few tiles.
    private static MapMarkList Village(float pixelsPerTile)
    {
        MapMarkList list = new();
        Vector2 at = new(440f, 220f);
        Vector2 Tile(float x, float y) => at + (new Vector2(x, y) * pixelsPerTile);
        void Add(MapMarkKind kind, MapMarkRank rank, Vector2 position, float half, string? name) =>
            list.Add(Mark(kind, rank, position.X, position.Y, half, half, name));

        Add(MapMarkKind.Hero, MapMarkRank.Hero, Tile(6f, -4f), 12f, null);
        Add(MapMarkKind.Village, MapMarkRank.Village, Tile(0f, 0f), 14f, "River Village");
        Add(MapMarkKind.Pin, MapMarkRank.Pin, Tile(10f, 8f), 9f, "Camp");
        Add(MapMarkKind.Pin, MapMarkRank.Chosen, Tile(-10f, -8f), 13f, "Old chest");
        Add(MapMarkKind.Death, MapMarkRank.Pin, Tile(0f, 9f), 7f, null);
        Add(MapMarkKind.Party, MapMarkRank.Party, Tile(-8f, 4f), 8f, "bartholomewvale");
        for (int i = 0; i < 6; i++)
        {
            Add(MapMarkKind.Actor, MapMarkRank.Folk, Tile((i * 5f) - 12f, 5f - (i % 3 * 5f)), 4.5f, null);
        }

        list.Order();
        return list;
    }

    private static MapMark Mark(MapMarkKind kind, MapMarkRank rank, float x, float y, float halfX, float halfY, string? name) =>
        new(kind, rank, new Vector2(x, y), new Vector2(halfX, halfY)) { Name = name };

    private static bool Overlap(RectangleF a, RectangleF b) => a.X < b.Right && b.X < a.Right && a.Y < b.Bottom && b.Y < a.Bottom;
}
