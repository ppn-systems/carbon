// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Trading;
using Carbon.Maps.Settlements.Buildings;

namespace Carbon.Economy.Settlements;

/// <summary>One villager a settlement has: who, where, how they walk and what they sell.</summary>
public readonly record struct SettlementPost
{
    /// <summary>Gets the NPC archetype in <c>npcs.json</c>.</summary>
    public required ushort ArchetypeId { get; init; }

    /// <summary>Gets how the tile is found.</summary>
    public required PostPlace Place { get; init; }

    /// <summary>Gets the villager's health.</summary>
    public required float Health { get; init; }

    /// <summary>Gets the villager's walking speed.</summary>
    public required float Speed { get; init; }

    /// <summary>Gets how far the villager walks from the post.</summary>
    public required float Patrol { get; init; }

    /// <summary>Gets the building of a <see cref="PostPlace.AtBuilding"/> post.</summary>
    public VillageBuildingRole Building { get; init; }

    /// <summary>Gets where an <see cref="PostPlace.AtBuilding"/> post stands without its building, or null for nobody.</summary>
    public PostFallback? Fallback { get; init; }

    /// <summary>Gets the tile of a <see cref="PostPlace.BesideTile"/> or <see cref="PostPlace.AtTile"/> post, from the centre.</summary>
    public int TileX { get; init; }

    /// <summary>Gets the tile of a <see cref="PostPlace.BesideTile"/> or <see cref="PostPlace.AtTile"/> post, from the centre.</summary>
    public int TileY { get; init; }

    /// <summary>Gets the profile the villager trades with (<see cref="TraderProfiles"/>), or null.</summary>
    public string? TraderProfileId { get; init; }

    /// <summary>Gets the post number of the trader's <see cref="TraderKey"/>.</summary>
    public byte TraderPost { get; init; }
}
