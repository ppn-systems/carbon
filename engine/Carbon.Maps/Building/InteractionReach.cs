// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Props;

namespace Carbon.Maps.Building;

/// <summary>
/// The reach of each thing a player walks up to and uses, read by the server's check, the client's key hint and the window
/// that closes when the player walks away. Crafting stations and station NPCs are <see cref="StationReach"/>'s.
/// </summary>
public static class InteractionReach
{
    private static readonly ThingReach s_stone = new(4.5f, ReachMeasure.ToTileCentre);
    private static readonly ThingReach s_mailbox = new(3f, ReachMeasure.TileSquare);

    /// <summary>Gets the reach of a structure.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The structure has no reach of its own.</exception>
    public static ThingReach Of(StructureKind structure)
    {
        if (structure is StructureKind.BountyBoard or StructureKind.Waystone or StructureKind.AirshipBalloon or
            StructureKind.CaveEntrance or StructureKind.CaveExit)
        {
            return s_stone;
        }

        return structure == StructureKind.Mailbox
            ? s_mailbox // ADR-110 D1
            : throw new ArgumentOutOfRangeException(nameof(structure), structure, "No reach stands for this structure.");
    }

    /// <summary>Gets the reach of a prop. A shrine is prayed at within the placement reach of <c>structures.json</c>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The prop has no reach of its own.</exception>
    public static ThingReach Of(MapPropKind prop, float placementReachTiles) => prop == MapPropKind.AncientShrine
        ? new ThingReach(placementReachTiles, ReachMeasure.ToTileCentre)
        : throw new ArgumentOutOfRangeException(nameof(prop), prop, "No reach stands for this prop.");
}
