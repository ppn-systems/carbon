// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Items.Inventory;
using Carbon.Contracts.Maps.Building;
using Carbon.Items.Definitions;

namespace Carbon.Items.Catalog;

/// <summary>
/// What a use of the hand or a placement is seen as (ADR-135). The server asks it to tell the others, the client to pose
/// its own hero, so the two cannot differ.
/// </summary>
public static class ItemActRules
{
    /// <summary>
    /// Gets the act of using <paramref name="held"/>: a meal, a drink, a thing put down, or else a swing. A charge is set
    /// down by bending to the ground (ADR-229). Any other consumable that is neither eaten nor drunk (a scroll, a map, a
    /// horn, a rune) is <see cref="PlayerAct.None"/>.
    /// </summary>
    /// <param name="held">What the hand holds, <see langword="null"/> for nothing.</param>
    /// <param name="entry">Its catalog entry.</param>
    /// <param name="isMeal">Whether <c>food.json</c> names it.</param>
    public static PlayerAct OfHeld(ItemArchetype? held, ItemCatalogEntry? entry, bool isMeal)
    {
        if (held is null)
        {
            return PlayerAct.Swing;
        }

        if (isMeal)
        {
            return PlayerAct.Eat;
        }

        if (held.Category == ItemCategory.Consumable)
        {
            if (held.Charge is not null)
            {
                return PlayerAct.Pluck;
            }

            if (entry is not null && ConsumableRules.IsDrink(entry))
            {
                return PlayerAct.Drink;
            }

            // What heals and is no potion is chewed.
            return held.HealHealth > 0f ? PlayerAct.Eat : PlayerAct.None;
        }

        if (held.Category != ItemCategory.Placeable)
        {
            return PlayerAct.Swing;
        }

        // A sapling is the one thing put down from the hand that is no structure.
        StructureKind structure = (StructureKind)held.PlaceableStructureType;
        return structure == StructureKind.None ? PlayerAct.Sow : OfStructure(structure);
    }

    /// <summary>Gets what putting <paramref name="structure"/> down is: a farm plot is tilled, anything else hammered.</summary>
    public static PlayerAct OfStructure(StructureKind structure) =>
        structure == StructureKind.FarmPlot ? PlayerAct.Till : PlayerAct.Hammer;
}
