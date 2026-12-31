// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Minimap.Markers;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The minimap lays its icons in the World Map's rank order (prompt 284 D6).</summary>
public sealed class MinimapIconPainterTests
{
    [Fact]
    public void RankOf_PlacesLieOverFolkAndFolkOverMonsters()
    {
        int village = (int)MapIconRank.Of(MinimapIconKind.Village);
        int trader = (int)MapIconRank.Of(MinimapIconKind.Trader);
        int monster = (int)MapIconRank.Of(MinimapIconKind.MonsterBoss);

        village.Should().BeGreaterThan(trader);
        trader.Should().BeGreaterThan(monster);
        MapIconRank.Of(MinimapIconKind.Player).Should().Be(MapIconRank.Of(MinimapIconKind.Trader));
        MapIconRank.Of(MinimapIconKind.WanderingTrader).Should().Be(MapIconRank.Of(MinimapIconKind.Trader));
    }
}
