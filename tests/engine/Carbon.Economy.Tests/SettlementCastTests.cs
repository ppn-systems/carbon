// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Settlements;
using System.Linq;
using Carbon.Economy.Trading;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Settlements.Buildings;
using Carbon.Maps.Worlds;
using Carbon.Progression.Actors;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

public sealed class SettlementCastTests
{
    [Theory]
    [InlineData(PointOfInterestKind.RiverVillage)]
    [InlineData(PointOfInterestKind.DesertVillage)]
    [InlineData(PointOfInterestKind.SnowVillage)]
    [InlineData(PointOfInterestKind.SwampVillage)]
    public void Of_AVillage_IsItsGuardTradersFortuneTellerAndSmith(PointOfInterestKind kind)
    {
        SettlementPost[] cast = SettlementCast.Of(kind).ToArray();

        cast.Select(p => p.ArchetypeId).Should().Equal(
            WorldActorCatalog.VillageGuard, WorldActorCatalog.VillageMerchant, WorldActorCatalog.GeneralTrader, WorldActorCatalog.OreBroker,
            WorldActorCatalog.Provisioner, WorldActorCatalog.ScrollMerchant, WorldActorCatalog.FortuneTeller, WorldActorCatalog.MasterBlacksmith);
        cast.Select(p => p.TraderProfileId).Where(p => p is not null).Should().Equal(
            "merchant", "general", "ore_broker", "provisioner", "scroll_merchant", "blacksmith");
        cast[^1].Fallback.Should().Be(new PostFallback(-1, 1, 64f), "without a smithy the smith stands at the plaza edge");
        cast.Skip(1).Take(4).Should().OnlyContain(p => p.Fallback == null, "a trader without its building is not there");
    }

    [Fact]
    public void Of_AShrine_IsItsKeeper() =>
        SettlementCast.Of(PointOfInterestKind.MountainShrine).ToArray().Should().ContainSingle()
            .Which.Should().Match<SettlementPost>(p => p.ArchetypeId == WorldActorCatalog.ShrineKeeper && p.Building == VillageBuildingRole.Shrine);

    [Fact]
    public void Of_ASiteWhereNobodyLives_IsEmpty() => SettlementCast.Of(PointOfInterestKind.None).IsEmpty.Should().BeTrue();

    [Fact]
    public void Skyhaven_InCode_IsTheAuctioneerAndTheTwoKeepers() =>
        SettlementCast.Skyhaven.ToArray().Select(p => p.ArchetypeId).Should().Equal(
            WorldActorCatalog.Auctioneer, WorldActorCatalog.TowerKeeper, WorldActorCatalog.RiftKeeper);

    [Theory]
    [InlineData(null, 70f, 8f)]
    [InlineData("merchant", 40f, 6f)]
    public void Placed_APlacement_WalksByWhetherItTrades(string? profile, float speed, float patrol)
    {
        SettlementPost post = SettlementCast.Placed(new HandCraftedNpcPlacement(205, profile, 1, -3, 4));

        post.Should().Match<SettlementPost>(p =>
            p.Place == PostPlace.AtTile && p.TileX == -3 && p.TileY == 4 && p.Speed == speed && p.Patrol == patrol && p.TraderProfileId == profile);
    }

    // A key seeds the trader's stock and names the stored sales, so it never changes for a given world.
    [Theory]
    [InlineData(705, -90, (byte)VillageBuildingRole.Stall, 2480701220403053106UL)]
    [InlineData(705, -90, TraderKey.ScrollMerchantPost, 12519314192339309937UL)]
    [InlineData(705, -90, TraderKey.WandererPost, 9471141385128865921UL)]
    public void Of_AKnownPost_IsTheKeyItAlwaysWas(int tileX, int tileY, byte post, ulong key) =>
        TraderKey.Of(tileX, tileY, post).Should().Be(key);
}
