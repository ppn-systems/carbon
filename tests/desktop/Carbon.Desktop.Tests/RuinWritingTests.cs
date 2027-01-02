// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Hud.Elements.Notices;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Settlements;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The carved stone of a ruin reads as one of its kind's writings, and no other stone reads at all.</summary>
public sealed class RuinWritingTests
{
    [Theory]
    [InlineData(PlaceKind.LeftHome, "ruin_words.home_")]
    [InlineData(PlaceKind.MinersCamp, "ruin_words.camp_")]
    [InlineData(PlaceKind.RootTemple, "ruin_words.temple_")]
    [InlineData(PlaceKind.GreatTemple, "ruin_words.temple_")]
    public void KeyAt_OnTheStoneOfARuin_IsAWritingOfItsKindThatHasWords(PlaceKind kind, string prefix)
    {
        UnderworldWorldGenerator world = new(1337UL);
        PlaceSites sites = FindKind(world, kind);
        HashSet<string> seen = [];
        List<VillagePlacement> pieces = [];
        for (int y = 0; y < 12; y++)
        {
            for (int x = 0; x < 12; x++)
            {
                PlaceSite site = sites.GetCell(x, y);
                if (!site.Exists)
                {
                    continue;
                }

                pieces.Clear();
                sites.Expand(in site, pieces);
                VillagePlacement stone = pieces.Find(p => p.Type == StructureKind.RunedStone);
                string? key = RuinWritingElement.KeyAt(world, world.Seed, stone.X, stone.Y);

                Assert.NotNull(key);
                Assert.StartsWith(prefix, key, System.StringComparison.Ordinal);
                Assert.True(GameText.Current.TryGet(key, out _), key);
                _ = seen.Add(key);
            }
        }

        Assert.Equal(RuinWritingElement.Writings, seen.Count);
    }

    [Fact]
    public void KeyAt_AwayFromEveryRuin_IsNull()
    {
        UnderworldWorldGenerator world = new(1337UL);

        // The landing of a hub is kept clear of ruins.
        (int x, int y) = world.SpawnTile;

        Assert.Null(RuinWritingElement.KeyAt(world, world.Seed, x, y));
    }

    private static PlaceSites FindKind(IPlaceWorld places, PlaceKind kind)
    {
        foreach (PlaceSites sites in places.Places)
        {
            if (sites.Kind == kind)
            {
                return sites;
            }
        }

        throw new KeyNotFoundException(kind.ToString());
    }
}
