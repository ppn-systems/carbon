// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Items.Crafting;
using Carbon.Maps.Building;
using Carbon.Maps.Streaming;
using Carbon.Progression.Actors;

namespace Carbon.Economy.Vendor;

/// <summary>
/// Which built station or station NPC serves each <see cref="CraftingStation"/>, shared by the server's checks and the
/// client's display so they agree. What is reached is <see cref="HandRule"/>'s. Allocation-free.
/// </summary>
public static class CraftingVenueRule
{
    /// <summary>
    /// Returns whether <paramref name="station"/> can be used at <paramref name="worldPos"/>: hand recipes anywhere; forge at
    /// an anvil or forge-artisan NPC; workbench at a built workbench; stove at a built stove, campfire or cooking pot;
    /// alchemy at a shrine keeper or alchemy bench; furnace recipes never (a placed furnace smelts them, ADR-053).
    /// </summary>
    /// <param name="station">The recipe's station.</param>
    /// <param name="hand">What the crafter's hand reaches.</param>
    /// <param name="worldPos">The crafter's position in world units.</param>
    /// <param name="hasNearbyNpc">Whether an NPC with the capability stands within the radius of the position.</param>
    /// <param name="npcReach">How far a station NPC serves, in world units; wider only for a window that is already open.</param>
    public static bool IsAvailable(
        CraftingStation station,
        HandRule hand,
        Vector2 worldPos,
        Func<Vector2, float, NpcCapabilities, bool> hasNearbyNpc,
        float npcReach = InteractionReach.TalkPx)
    {
        ArgumentNullException.ThrowIfNull(hand);
        ArgumentNullException.ThrowIfNull(hasNearbyNpc);
        return station switch
        {
            CraftingStation.None => true,
            CraftingStation.Forge => hasNearbyNpc(worldPos, npcReach, NpcCapabilities.ForgeArtisan) ||
                                     IsBuilt(StructureKind.ForgeAnvil, StructureKind.ForgeAnvil, hand, worldPos),
            CraftingStation.Workbench => IsBuilt(StructureKind.Workbench, StructureKind.Workbench, hand, worldPos),
            CraftingStation.Stove => IsBuilt(StructureKind.Stove, StructureKind.Campfire, hand, worldPos) ||
                                     IsBuilt(StructureKind.CookingPot, StructureKind.CookingPot, hand, worldPos),
            CraftingStation.Alchemy => hasNearbyNpc(worldPos, npcReach, NpcCapabilities.Shrine) ||
                                       IsBuilt(StructureKind.AlchemyBench, StructureKind.AlchemyBench, hand, worldPos),
            CraftingStation.Furnace => false,
            _ => false,
        };
    }

    /// <summary>The station a built structure serves; <see cref="CraftingStation.None"/> for anything else.</summary>
    /// <param name="kind">Structure.</param>
    public static CraftingStation StationOf(StructureKind kind) =>
        kind is StructureKind.ForgeAnvil ? CraftingStation.Forge
        : kind is StructureKind.Workbench ? CraftingStation.Workbench
        : kind is StructureKind.Stove or StructureKind.Campfire or StructureKind.CookingPot ? CraftingStation.Stove
        : kind is StructureKind.AlchemyBench ? CraftingStation.Alchemy
        : CraftingStation.None;

    private static bool IsBuilt(StructureKind first, StructureKind second, HandRule hand, Vector2 worldPos) =>
        hand.TryFindPiece(worldPos, first, second, InteractionReach.Station, out _, out _);
}
