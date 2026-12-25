// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// The second line of each shown recipe row: how many can be made, or what is missing. Built again only when the row's
/// recipe or plan, or the language, changes.
/// </summary>
internal sealed class CraftRowNotes
{
    private readonly (uint Recipe, CraftPlan Plan, int Missing, int Extra, int Language)[] _keys =
        new (uint, CraftPlan, int, int, int)[CraftingModalLayout.VisibleRows];
    private readonly string[] _notes = new string[CraftingModalLayout.VisibleRows];

    public string Get(int row, SyncedItemCatalog items, CraftingRecipe recipe, in CraftPlan plan, ReadOnlySpan<ItemSlot> slots, Func<uint, int> stored)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(stored);
        int missing = -1;
        int extra = 0;
        if (plan.Block == CraftBlock.Materials)
        {
            for (int i = 0; i < recipe.Ingredients.Count; i++)
            {
                RecipeIngredient ingredient = recipe.Ingredients[i];
                if (PlayerInventoryLayout.CountItem(slots, ingredient.ItemId) + stored(ingredient.ItemId) < ingredient.Quantity)
                {
                    extra += missing < 0 ? 0 : 1;
                    missing = missing < 0 ? i : missing;
                }
            }
        }

        (uint, CraftPlan, int, int, int) key = (recipe.Id, plan, missing, extra, GameText.Current.Version);
        if (_keys[row] != key || _notes[row] is null)
        {
            _keys[row] = key;
            _notes[row] = Describe(items, recipe, in plan, missing, extra);
        }

        return _notes[row];
    }

    private static string Describe(SyncedItemCatalog items, CraftingRecipe recipe, in CraftPlan plan, int missing, int extra)
    {
        switch (plan.Block)
        {
            case CraftBlock.None:
                return GameText.Format("craft.can_make", new TextArg("count", plan.Max));
            case CraftBlock.Materials when missing >= 0:
                TextArg item = new("item", items.GetDisplayName(recipe.Ingredients[missing].ItemId));
                return extra > 0
                    ? GameText.Format("craft.missing_more", item, new TextArg("count", extra))
                    : GameText.Format("craft.missing", item);
            case CraftBlock.Station:
                return GameText.Format("craft.need_station", new TextArg("station", GameText.Get(CraftingStationNames.Key(recipe.Station))));
            case CraftBlock.Gold:
                return GameText.Get("craft.blocked.gold");
            case CraftBlock.Room:
                return GameText.Get("craft.blocked.room");
            case CraftBlock.Materials:
            default:
                return GameText.Get("craft.blocked.materials");
        }
    }
}
