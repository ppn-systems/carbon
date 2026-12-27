// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Common.Worlds;
using Carbon.Maps.Travel;
using Carbon.Maps.Worlds;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>The rules of a journey by hand (ADR-187).</summary>
public sealed class JourneyRuleTests
{
    private const float Tile = 32f;
    private static readonly Vector2 s_stood = new(100f, 200f);

    [Fact]
    public void IntoTheTownFromTheOpenLand_TheStoneUsedIsRemembered() =>
        ReturnPlaceRule.Remember(WorldKind.Overworld, false, WorldKind.TownHub, s_stood, (10, -3), Tile)
            .Should().Be(new Vector2(336f, -80f));

    [Fact]
    public void IntoTheTownByScroll_TheSpotStoodOnIsRemembered() =>
        ReturnPlaceRule.Remember(WorldKind.Overworld, false, WorldKind.TownHub, s_stood, null, Tile).Should().Be(s_stood);

    [Theory]
    [InlineData(WorldKind.Dungeon, false, WorldKind.TownHub)]
    [InlineData(WorldKind.TownHub, false, WorldKind.TownHub)]
    [InlineData(WorldKind.Overworld, true, WorldKind.TownHub)]
    [InlineData(WorldKind.Overworld, false, WorldKind.Dungeon)]
    public void EveryOtherJourney_KeepsWhatIsStored(WorldKind source, bool arena, WorldKind target) =>
        ReturnPlaceRule.Remember(source, arena, target, s_stood, (1, 1), Tile).Should().BeNull();

    [Fact]
    public void TilesAtTheDock_NeverNameTheDock_AndBeginOnTheTownsSide()
    {
        (int X, int Y)[] tiles = DockArrivalTiles.Around((0, 41));

        tiles.Should().NotContain((0, 41)).And.OnlyHaveUniqueItems().And.HaveCount(24);
        tiles[0].Y.Should().BeLessThan(41);
        tiles.TakeWhile(t => t.Y < 41).Should().HaveCount(10);
        tiles.Should().OnlyContain(t => Math.Abs(t.X) <= DockArrivalTiles.Reach && Math.Abs(t.Y - 41) <= DockArrivalTiles.Reach);
    }

    [Fact]
    public void ShippedTimes_AreThoseOfTheCatalog_AndAZeroIsRefused()
    {
        JourneyTimings shipped = WorldTemplateCatalog.LoadEmbedded().All[0].Journeys;
        shipped.Should().Be(new JourneyTimings(5f, 5f, 2f, 4f));

        Action zero = () => _ = (shipped with { RecallSeconds = 0f }).Validated();

        zero.Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void Load_ACatalogWithoutTimes_IsRefused()
    {
        Action load = () => WorldTemplateCatalog.LoadFromJson("""{ "worlds": [] }""");

        load.Should().Throw<InvalidDataException>().WithMessage("*journeys*");
    }
}
