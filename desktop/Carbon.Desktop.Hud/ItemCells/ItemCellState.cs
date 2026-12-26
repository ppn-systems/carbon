// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Items.Enhancement;
using Carbon.Desktop.Rendering.World.Actors;

namespace Carbon.Desktop.Hud.ItemCells;

/// <summary>What one cell shows. <see cref="Of"/> takes the facts of an item; the window adds what it knows about the cell.</summary>
internal readonly record struct ItemCellState
{
    /// <summary>Gets whether nothing is in the cell.</summary>
    public bool Empty { get; init; }

    public uint ItemId { get; init; }

    public int Amount { get; init; }

    public byte Level { get; init; }

    public EnchantGlow Glow { get; init; }

    /// <summary>Gets the rarity bar's colour; none when its alpha is 0.</summary>
    public ColorRgba Rarity { get; init; }

    public ItemWear? Wear { get; init; }

    public bool Hover { get; init; }

    /// <summary>Gets whether the cell is chosen, or its stack carried.</summary>
    public bool Chosen { get; init; }

    /// <summary>Gets whether the item is in a basket, an offer or reserved.</summary>
    public bool SetAside { get; init; }

    public bool Favorite { get; init; }

    /// <summary>Gets whether the window does not take the item.</summary>
    public bool Refused { get; init; }

    /// <summary>Gets whether the room is not yet owned.</summary>
    public bool Locked { get; init; }

    /// <summary>Gets the state of the cell a carried stack came from.</summary>
    public static ItemCellState Carried => new() { Empty = true, Chosen = true };

    /// <summary>Gets the state of a cell of a plain stack, one that is not anybody's piece and so never worn or forged.</summary>
    public static ItemCellState OfStack(ItemRules rules, uint itemId, int amount = 1)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (itemId == 0)
        {
            return new ItemCellState { Empty = true };
        }

        ItemRarity rarity = ItemRarities.Of(rules, itemId);
        return new ItemCellState { ItemId = itemId, Amount = amount, Rarity = rarity == ItemRarity.Common ? default : ItemRarityColors.GetBorder(rarity) };
    }

    /// <summary>Gets the state of a cell that holds <paramref name="item"/>.</summary>
    public static ItemCellState Of(ItemRules rules, in ItemSlot item)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (item.IsEmpty)
        {
            return new ItemCellState { Empty = true };
        }

        ItemRarity rarity = ItemRarities.Of(rules, item.ItemId);
        return new ItemCellState
        {
            ItemId = item.ItemId,
            Amount = item.Quantity,
            Level = ItemEnhancementPolicy.GetUpgradeLevel(in item),
            Glow = rules.Enchantments.GetGlow(item.Enchantments),
            Rarity = rarity == ItemRarity.Common ? default : ItemRarityColors.GetBorder(rarity),
            Wear = ItemWear.Of(rules, in item),
        };
    }
}
