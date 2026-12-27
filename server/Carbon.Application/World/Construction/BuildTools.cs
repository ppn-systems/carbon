// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World.Construction;

/// <summary>What a player needs in hand to build: the hammer, or the kit that goes up by hand. Call under the world lock.</summary>
internal sealed class BuildTools(ConstructionEngine building, WorldTables tables)
{
    // A structure the catalog does not know asks for a tier no tool has, so only the kit or creative mode gets past.
    public bool MayPlace(PlayerState state, StructureKind type) =>
        tables.ItemRules.CanPlaceStructure(
            state.Inventory.Slots,
            state.Session.SelectedHotbarSlot,
            type,
            building.Catalog.TryGet(type, out StructureDefinition definition) ? definition.ToolTier : byte.MaxValue,
            state.IsCreative);

    /// <summary>Gets whether the player's selected slot holds the kit of the piece.</summary>
    public bool IsKitInHand(PlayerState state, StructureKind type) =>
        tables.ItemRules.IsKitInHand(state.Inventory.Slots, state.Session.SelectedHotbarSlot, type);

    /// <summary>
    /// Gets whether the tile holds an open frame of this kind, built from its own kit, that the actor may work on: taking
    /// it up asks for no tool, for the kit may lie in the frame already.
    /// </summary>
    public bool CanTakeUpByHand(in BuildActor actor, int tileX, int tileY, StructureKind type) =>
        building.Sites.FindFrame(actor, tileX, tileY, type).IsSuccess && this.IsBuiltFromItsKit(type);

    /// <summary>A kit goes up by hand: a frame that costs nothing but its own kit asks for no tool.</summary>
    public BuildActor Equipped(in BuildActor actor, ConstructionSite site) =>
        this.IsBuiltFromItsKit(site.Type) ? actor with { ToolTier = byte.MaxValue } : actor;

    private bool IsBuiltFromItsKit(StructureKind type) =>
        building.Catalog.TryGet(type, out StructureDefinition definition) && tables.ItemRules.IsBuiltFromItsKit(type, definition.Cost);
}
