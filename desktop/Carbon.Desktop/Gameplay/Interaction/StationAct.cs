// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Interaction;
using Carbon.Economy.Vendor;
using Carbon.Items.Crafting;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Gameplay.Interaction;

/// <summary>
/// What the interact key does at a built crafting station. Which structure serves which station is
/// <see cref="CraftingVenueRule.StationOf"/>'s, the rule the server asks.
/// </summary>
internal static class StationAct
{
    /// <summary>Gets the act at <paramref name="structure"/>, or <see cref="InteractionKind.None"/> for no station.</summary>
    public static InteractionKind Of(StructureKind structure) => CraftingVenueRule.StationOf(structure) switch
    {
        CraftingStation.Forge => InteractionKind.Forge,
        CraftingStation.Workbench => InteractionKind.Craft,
        CraftingStation.Stove => InteractionKind.Cook,
        CraftingStation.Alchemy => InteractionKind.Brew,
        CraftingStation.None or CraftingStation.Furnace => InteractionKind.None,
        _ => InteractionKind.None,
    };

    /// <summary>Gets the station whose recipes the act of <paramref name="kind"/> opens.</summary>
    public static CraftingStation StationOf(InteractionKind kind) =>
        kind == InteractionKind.Craft ? CraftingStation.Workbench
        : kind == InteractionKind.Cook ? CraftingStation.Stove
        : kind == InteractionKind.Brew ? CraftingStation.Alchemy
        : CraftingStation.None;
}
