// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Economy.Auction;
using Carbon.Economy.Trading;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Settlements.Buildings;
using Carbon.Maps.Worlds;
using Carbon.Progression.Actors;

namespace Carbon.Economy.Settlements;

/// <summary>
/// Who lives where (ADR-025): the posts of each kind of settlement, in the order they are filled, and the posts that stand
/// by themselves. The first post of a settlement is its keeper.
/// </summary>
public static class SettlementCast
{
    private static readonly SettlementPost[] s_village =
    [
        Keeper(WorldActorCatalog.VillageGuard, VillageBuildingRole.Plaza, new PostFallback(0, 0, 64f)),
        Trader(WorldActorCatalog.VillageMerchant, VillageBuildingRole.Stall, TraderProfiles.Merchant),
        Trader(WorldActorCatalog.GeneralTrader, VillageBuildingRole.Store, TraderProfiles.General),
        Trader(WorldActorCatalog.OreBroker, VillageBuildingRole.OreExchange, TraderProfiles.OreBroker),
        Trader(WorldActorCatalog.Provisioner, VillageBuildingRole.FoodMarket, TraderProfiles.Provisioner),
        new()
        {
            ArchetypeId = WorldActorCatalog.ScrollMerchant,
            Place = PostPlace.BesideKeeper,
            Health = 200f,
            Speed = 40f,
            Patrol = 6f,
            TraderProfileId = TraderProfiles.ScrollMerchant,
            TraderPost = TraderKey.ScrollMerchantPost,
        },
        new()
        {
            ArchetypeId = WorldActorCatalog.FortuneTeller,
            Place = PostPlace.BesideKeeper,
            Health = 200f,
            Speed = 40f,
            Patrol = 6f,
        },

        // The blacksmith works at the smithy's forge; without a smithy (cramped site) at the plaza edge.
        new()
        {
            ArchetypeId = WorldActorCatalog.MasterBlacksmith,
            Place = PostPlace.AtBuilding,
            Health = 250f,
            Speed = 45f,
            Patrol = 12f,
            Building = VillageBuildingRole.Smithy,
            Fallback = new PostFallback(-1, 1, 64f),
            TraderProfileId = TraderProfiles.Blacksmith,
            TraderPost = (byte)VillageBuildingRole.Smithy,
        },
    ];

    private static readonly SettlementPost[] s_shrine =
        [Keeper(WorldActorCatalog.ShrineKeeper, VillageBuildingRole.Shrine, new PostFallback(1, 1, 64f))];

    // Skyhaven's posts that stand in code; the others are in skyhaven.json (ADR-050).
    private static readonly SettlementPost[] s_skyhaven =
    [
        // The auction tile (ADR-086 D2): the auctioneer does not patrol, so reach is stable.
        new()
        {
            ArchetypeId = WorldActorCatalog.Auctioneer,
            Place = PostPlace.AtTile,
            Health = 200f,
            Speed = 0f,
            Patrol = 0f,
            TileX = AuctionSite.TileX,
            TileY = AuctionSite.TileY,
        },

        // ADR-095 D1 and ADR-106 D1: beside the plaza.
        new()
        {
            ArchetypeId = WorldActorCatalog.TowerKeeper,
            Place = PostPlace.BesideTile,
            Health = 200f,
            Speed = 40f,
            Patrol = 0f,
            TileX = -8,
            TileY = -6,
        },
        new()
        {
            ArchetypeId = WorldActorCatalog.RiftKeeper,
            Place = PostPlace.BesideTile,
            Health = 200f,
            Speed = 40f,
            Patrol = 0f,
            TileX = 8,
            TileY = -6,
        },
    ];

    /// <summary>Gets the wandering trader, who stands beside the village well (ADR-089 D1).</summary>
    public static SettlementPost WanderingTrader { get; } = new()
    {
        ArchetypeId = Maps.Settlements.WanderingTraderNpc.ArchetypeId,
        Place = PostPlace.BesideTile,
        Health = 200f,
        Speed = 40f,
        Patrol = 6f,
        TraderProfileId = TraderProfiles.Wanderer,
        TraderPost = TraderKey.WandererPost,
    };

    /// <summary>Gets the festival keeper, who stands beside the tile of the festival rules (ADR-109 D3).</summary>
    public static SettlementPost FestivalKeeper { get; } =
        new()
        {
            ArchetypeId = WorldActorCatalog.FestivalKeeper,
            Place = PostPlace.BesideTile,
            Health = 200f,
            Speed = 0f,
            Patrol = 0f,
        };

    /// <summary>Gets the keeper of a wayfarer inn, who stands behind its counter and stays there (ADR-212 D4).</summary>
    public static SettlementPost Innkeeper { get; } =
        new()
        {
            ArchetypeId = WorldActorCatalog.Innkeeper,
            Place = PostPlace.AtTile,
            Health = 200f,
            Speed = 0f,
            Patrol = 0f,
            TraderProfileId = TraderProfiles.Innkeeper,
            TraderPost = TraderKey.InnkeeperPost,
        };

    /// <summary>Gets the old angler on the head of a lighthouse's pier, who stays there (ADR-210 D5).</summary>
    public static SettlementPost OldAngler { get; } =
        new()
        {
            ArchetypeId = WorldActorCatalog.OldAngler,
            Place = PostPlace.AtTile,
            Health = 200f,
            Speed = 0f,
            Patrol = 0f,
            TraderProfileId = TraderProfiles.Angler,
            TraderPost = TraderKey.AnglerPost,
        };

    /// <summary>Gets the posts of Skyhaven that are not in <c>skyhaven.json</c>.</summary>
    public static ReadOnlySpan<SettlementPost> Skyhaven => s_skyhaven;

    /// <summary>Gets the posts of a settlement of a kind, its keeper first; none for a site where nobody lives.</summary>
    public static ReadOnlySpan<SettlementPost> Of(PointOfInterestKind kind)
    {
        if (kind.IsVillage())
        {
            return s_village;
        }

        return kind == PointOfInterestKind.MountainShrine ? s_shrine : [];
    }

    /// <summary>Gets the post of a placement of <c>skyhaven.json</c>.</summary>
    public static SettlementPost Placed(HandCraftedNpcPlacement placement)
    {
        ArgumentNullException.ThrowIfNull(placement);
        bool trades = !string.IsNullOrEmpty(placement.TraderProfileId);
        return new SettlementPost
        {
            ArchetypeId = placement.ArchetypeId,
            Place = PostPlace.AtTile,
            Health = 200f,
            Speed = trades ? 40f : 70f,
            Patrol = trades ? 6f : 8f,
            TileX = placement.TileX,
            TileY = placement.TileY,
            TraderProfileId = trades ? placement.TraderProfileId : null,
            TraderPost = placement.RoleIndex,
        };
    }

    private static SettlementPost Keeper(ushort archetype, VillageBuildingRole building, PostFallback fallback) => new()
    {
        ArchetypeId = archetype,
        Place = PostPlace.AtBuilding,
        Health = 200f,
        Speed = 70f,
        Patrol = fallback.Patrol,
        Building = building,
        Fallback = fallback,
    };

    // A trader stands at its building's NPC spot (behind the market stall, at the store counter) and barely moves.
    private static SettlementPost Trader(ushort archetype, VillageBuildingRole building, string profile) => new()
    {
        ArchetypeId = archetype,
        Place = PostPlace.AtBuilding,
        Health = 180f,
        Speed = 40f,
        Patrol = 6f,
        Building = building,
        TraderProfileId = profile,
        TraderPost = (byte)building,
    };
}
