// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Hud.Economy.Storage;
using Carbon.Contracts.Maps.Building;
using Carbon.Economy.Vendor;
using Carbon.Maps.Building;

namespace Carbon.App.Gameplay.Interaction;

/// <summary>What the interact key does at a built structure that is no door, and how far off it does it.</summary>
internal static class StructureAct
{
    /// <summary>
    /// Gets the act at <paramref name="structure"/> standing on a tile of <paramref name="worldId"/>, or
    /// <see cref="InteractionKind.None"/>.
    /// </summary>
    public static InteractionKind Of(StructureKind structure, string worldId, int tileX, int tileY) =>
        structure is StructureKind.AirshipBalloon ? InteractionKind.Portal
        : structure is StructureKind.CaveEntrance ? InteractionKind.EnterCave
        : structure is StructureKind.CaveExit ? InteractionKind.ExitCave
        : structure is StructureKind.DeepShaft ? InteractionKind.DescendShaft
        : structure is StructureKind.DeepAscent ? InteractionKind.ClimbAscent
        : structure is StructureKind.Waystone ? InteractionKind.Waystone
        : structure is StructureKind.Mailbox ? InteractionKind.Mailbox
        : structure is StructureKind.BountyBoard ? InteractionKind.BountyBoard
        : structure is StructureKind.InnBoard ? InteractionKind.InnBoard
        : structure is StructureKind.Furnace ? InteractionKind.Furnace
        : structure is StructureKind.WoodChest or StructureKind.CryptChest or StructureKind.MinerCache or StructureKind.OldChest or StructureKind.SeaChest
            ? OfChest(worldId, tileX, tileY)
        : StationAct.Of(CraftingVenueRule.StationOf(structure));

    /// <summary>
    /// Gets the reach the hand is asked for at a structure with the act <paramref name="act"/>, and the reach the act is
    /// offered at. A box and a furnace ask the hand as a station does and are offered no farther than their own reach.
    /// </summary>
    public static (ThingReach Asked, ThingReach Offered) ReachOf(StructureKind structure, InteractionKind act)
    {
        if (act is InteractionKind.Forge or InteractionKind.Craft or InteractionKind.Cook or InteractionKind.Brew)
        {
            return (InteractionReach.Station, InteractionReach.Station);
        }

        ThingReach own = InteractionReach.Of(structure);
        return (act is InteractionKind.Furnace or InteractionKind.Chest or InteractionKind.GuildVault ? InteractionReach.Station : own, own);
    }

    // The chest on the guild's tile opens the vault.
    private static InteractionKind OfChest(string worldId, int tileX, int tileY) =>
        GuildVaultChest.TryGet(worldId, out int vaultX, out int vaultY) && tileX == vaultX && tileY == vaultY
            ? InteractionKind.GuildVault
            : InteractionKind.Chest;
}
