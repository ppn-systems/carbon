// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Audio.Tracking;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;

namespace Carbon.Desktop.Gameplay.Audio;

/// <summary>Watches the bag and the furnace for goods the hero asked to have made.</summary>
internal sealed class GoodsLook
{
    private readonly ItemSlot[] _bag = new ItemSlot[128];
    private readonly CraftWatch _crafts = new();

    /// <summary>Takes note that the hero asked for this recipe, so that the arrival of its goods is heard.</summary>
    public void CraftAsked(IWorldInventoryView inventory, ushort recipeId)
    {
        if (inventory.Items.Rules.Recipes.TryGet(recipeId, out CraftingRecipe? recipe))
        {
            inventory.CopyInventorySlots(_bag);
            _crafts.Await(recipe.Output.ItemId, _bag);
        }
    }

    /// <summary>Looks into the bag for this frame and returns it, valid until the next look.</summary>
    public ReadOnlySpan<ItemSlot> Look(IWorldInventoryView inventory, float dt)
    {
        inventory.CopyInventorySlots(_bag);
        _crafts.Look(_bag, dt);
        return _bag;
    }

    /// <summary>What has been made, by hand and at the furnace.</summary>
    public MadeGoods Made(IFurnaceSession smelting) => new(
        _crafts.Done,
        smelting.Active is { } furnace ? new FurnaceOutput(furnace.TileX, furnace.TileY, furnace.OutputCount) : null);
}
