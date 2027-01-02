// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Maps.Building;

/// <summary>
/// The reach of each thing a player walks up to and uses, read by the server's check, the client's key hint and the window
/// that closes when the player walks away. The distances of doors and of boxes are the key hint's alone: no server check
/// asks them. What may stand between is <see cref="HandRule"/>'s.
/// </summary>
public static class InteractionReach
{
    /// <summary>World units from the player at which a person (trader, smith, shrine keeper) is talked to.</summary>
    public const float TalkPx = 175f;

    /// <summary>World units from the player at which a ground drop is picked up by hand.</summary>
    public const float PickupPx = 84f;

    /// <summary>Gets the reach of a built station, a box or a furnace: five tiles on either axis.</summary>
    public static ThingReach Station { get; } = new(5f, ReachMeasure.TileSquare);

    private static readonly ThingReach s_stone = new(4.5f, ReachMeasure.ToTileCentre);
    private static readonly ThingReach s_mailbox = new(3f, ReachMeasure.TileSquare);

    // Where the key hint of a door and of a box stands. The server grants both from farther away.
    private static readonly ThingReach s_door = new(2.5f, ReachMeasure.ToTileCentre);
    private static readonly ThingReach s_box = new(3.5f, ReachMeasure.ToTileCentre);

    /// <summary>Gets the reach of a structure.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The structure has no reach of its own.</exception>
    public static ThingReach Of(StructureKind structure)
    {
        if (structure is StructureKind.BountyBoard or StructureKind.InnBoard or StructureKind.Waystone or StructureKind.AirshipBalloon or
            StructureKind.CaveEntrance or StructureKind.CaveExit or StructureKind.DeepShaft or StructureKind.DeepAscent)
        {
            return s_stone;
        }

        if (structure is StructureKind.WoodDoor or StructureKind.StoneDoor or StructureKind.MetalDoor)
        {
            return s_door;
        }

        if (structure is StructureKind.WoodChest or StructureKind.CryptChest or StructureKind.MinerCache or StructureKind.OldChest or StructureKind.SeaChest or StructureKind.Furnace)
        {
            return s_box;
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
