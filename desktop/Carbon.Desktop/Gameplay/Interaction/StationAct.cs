// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Interaction;
using Carbon.Items.Crafting;

namespace Carbon.Desktop.Gameplay.Interaction;

/// <summary>
/// The act of each crafting station, read both ways. Which structure serves which station is
/// <c>CraftingVenueRule.StationOf</c>'s, the rule the server asks.
/// </summary>
internal static class StationAct
{
    /// <summary>Gets the act at <paramref name="station"/>, or <see cref="InteractionKind.None"/> for one the key does not serve.</summary>
    public static InteractionKind Of(CraftingStation station) => station switch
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
