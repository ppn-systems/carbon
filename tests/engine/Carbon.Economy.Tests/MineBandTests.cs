// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Economy.Treasure;
using Carbon.Maps.Caverns.Kinds;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>The chest tables of the mines follow the ore bands of the mines (ADR-194 D5).</summary>
public sealed class MineBandTests
{
    [Fact]
    public void ChestBands_FollowTheOreBandsOfEveryKind_AndOneMoreForTheLastLands()
    {
        MineLootBand[] chests = [.. TreasureTable.LoadFromJson(ShippedConfig.Read("treasure.json"), ShippedConfig.Items).MineLoot.All];

        foreach (MineKind kind in Enum.GetValues<MineKind>())
        {
            int[] ores = [.. MineCatalog.Shipped[kind].Bands.Select(band => band.MinTier)];
            chests.Where(band => band.MinTiles == 0).Select(band => band.MinTier).Should().Equal(ores, $"{kind} has a chest table per ore band");
        }

        chests.Where(band => band.MinTiles > 0).Should().ContainSingle()
            .Which.MinTier.Should().Be(MineCatalog.Shipped[MineKind.Stone].Bands[^1].MinTier, "the last lands lie past the last band");
    }
}
