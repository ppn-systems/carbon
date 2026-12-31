// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Inventory;
using Carbon.Data.Registry;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Rendering.World.Actors.Badges;
using Carbon.Desktop.Ui.Skin;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enhancement;
using Carbon.Progression.Skills;
using Carbon.Survival.Food;

namespace Carbon.Desktop.Hud.ItemCells.Cards;

/// <summary>
/// Collects what the card of an item says. One per window: the content is rebuilt only when the card would change, so
/// hovering does not allocate every frame.
/// </summary>
/// <param name="showValue">
/// <see langword="false"/> beside a trader's prices, where the catalog value would read as a second price.
/// </param>
/// <param name="comparesHeld">
/// <see langword="false"/> for a preview of an item nobody owns yet (creative catalog, lucky wheel), which compares armor
/// only.
/// </param>
/// <param name="namesSources">
/// <see langword="false"/> where the places an item is found stand beside the card as rows (the codex).
/// </param>
internal sealed class ItemCard(bool showValue = true, bool comparesHeld = true, bool namesSources = true)
{
    private Key _key;

    public ItemCardContent Content { get; } = new();

    /// <summary>Fills the card of <paramref name="item"/>.</summary>
    /// <param name="combat">The hero's figures and state.</param>
    /// <param name="inventoryView">The bag and the item tables.</param>
    /// <param name="item">Hovered item.</param>
    /// <param name="slot">
    /// Inventory slot the item sits in, which it is then not compared with; -1 for an item that is not in the inventory.
    /// </param>
    /// <param name="actions">What a click does on the hovered cell.</param>
    /// <param name="favorite">Whether the item is a favourite.</param>
    public ItemCardContent Fill(
        IWorldCombatView combat, IWorldInventoryView inventoryView, in ItemSlot item, int slot = -1,
            ItemCardActions actions = ItemCardActions.None, bool favorite = false)
    {
        ArgumentNullException.ThrowIfNull(combat);
        ArgumentNullException.ThrowIfNull(inventoryView);
        if (item.IsEmpty)
        {
            this.Content.Clear();
            _key = default;
            return this.Content;
        }

        Span<ItemSlot> inventory = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventoryView.CopyInventorySlots(inventory);
        this.Fill(inventoryView.Items, inventoryView.Foods, in item, slot, inventory, comparesHeld ? inventoryView.SelectedHotbarSlot : -1,
            actions, favorite, combat.Skills.Current);
        return this.Content;
    }

    /// <summary>Fills the card from the tables and slots it is given.</summary>
    public void Fill(
        SyncedItemCatalog items,
        SyncedFoodCatalog? foods,
        in ItemSlot item,
        int slot,
        ReadOnlySpan<ItemSlot> inventory,
        int heldSlot,
        ItemCardActions actions = ItemCardActions.None,
        bool favorite = false,
        DefinitionRegistry<ushort, SkillDefinition>? skills = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        Span<uint> ids = stackalloc uint[PlayerInventoryLayout.ArmorSlotCount];
        ItemSetTooltipLines.CopyWorn(inventory, ids);
        Key key = new(
            item,
            slot,
            ItemComparison.FindWorn(items.Rules, in item, slot, inventory, heldSlot),
            GameText.Current.Version,
            foods?.Current,
            (ids[0], ids[1], ids[2], ids[3]),
            actions,
            favorite,
            skills);
        if (key == _key && !this.Content.IsEmpty)
        {
            return;
        }

        _key = key;
        this.Content.Clear();
        if (!item.IsEmpty)
        {
            this.Build(items, foods, in item, slot, inventory, in key);
        }
    }

    private static string KindLine(ItemRarity rarity, ItemCatalogEntry? entry, int slot)
    {
        string category = GameText.Get(entry?.Category switch
        {
            ItemCategory.Resource => "tooltip.category.material",
            ItemCategory.Consumable => "tooltip.category.consumable",
            ItemCategory.Tool => "tooltip.category.tool",
            ItemCategory.Weapon => "tooltip.category.weapon",
            ItemCategory.Armor => "tooltip.category.armor",
            ItemCategory.Accessory => "tooltip.category.accessory",
            ItemCategory.Placeable => "tooltip.category.placeable",
            ItemCategory.Quest => "tooltip.category.quest",
            ItemCategory.None or null or _ => "tooltip.category.item",
        });
        string tier = entry is { Tier: > 0 } ? ", " + GameText.Format("tooltip.tier", new TextArg("tier", entry.Tier)) : string.Empty;
        string worn = slot >= PlayerInventoryLayout.BagLimit ? ", " + GameText.Get("tooltip.equipped") : string.Empty;
        return GameText.Format(
            "tooltip.kind",
            new TextArg("rarity", ItemRarities.NameOf(rarity)),
            new TextArg("category", category),
            new TextArg("tier", tier),
            new TextArg("equipped", worn));
    }

    private void Build(SyncedItemCatalog items, SyncedFoodCatalog? foods, in ItemSlot item, int slot, ReadOnlySpan<ItemSlot> inventory, in Key key)
    {
        ItemRules rules = items.Rules;
        ItemCardContent content = this.Content;
        byte level = ItemEnhancementPolicy.GetUpgradeLevel(in item);
        _ = rules.ItemCatalog.TryGet(item.ItemId, out ItemCatalogEntry? entry);
        _ = rules.Items.TryGet(item.ItemId, out ItemArchetype? def);
        ItemRarity rarity = entry?.Rarity ?? ItemRarity.Common;
        string name = entry is null ? rules.GetDisplayName(item.ItemId) : GameText.ItemName(entry.Code, rules.GetDisplayName(item.ItemId));
        content.SetHead(
            level > 0 ? GameText.Format("inventory.enhanced_name", new TextArg("name", name), new TextArg("level", level)) : name,
            ItemRarityColors.GetTitle(rarity),
            KindLine(rarity, entry, slot),
            item.ItemId,
            level,
            rules.Enchantments.GetGlow(item.Enchantments),
            rarity == ItemRarity.Common ? UiPalette.BorderOuter : ItemRarityColors.GetBorder(rarity));

        if (def is not null)
        {
            ItemCardStats.Append(rules, def, entry, in item, key.Compared, key.Skills, content);
            ItemCardDetails.Enchantments(rules, in item, content);
            ItemCardDetails.Gems(rules, def, in item, content);
            content.Group();
            ItemSetTooltipLines.Append(rules, item.ItemId, slot, inventory, content);
            ItemCardDetails.Effect(def, content);
        }

        ItemCardDetails.Condition(items, foods, def, in item, content);
        if (showValue)
        {
            ItemCardDetails.Value(entry, in item, content);
        }

        ItemCardDetails.UseAndSource(entry, def, content, namesSources);
        if ((key.Actions & ItemCardActions.QuickMove) != 0)
        {
            content.Action(GameText.Get("tooltip.action.shift_click"), GameText.Get("tooltip.action.move"));
        }

        if ((key.Actions & ItemCardActions.Split) != 0 && item.Quantity > 1)
        {
            content.Action(GameText.Get("tooltip.action.ctrl_click"), GameText.Get("tooltip.action.split"));
        }

        if ((key.Actions & ItemCardActions.Favorite) != 0)
        {
            content.Action(GameText.Get("tooltip.action.alt_click"), GameText.Get(key.IsFavorite ? "tooltip.action.unfavorite" : "tooltip.action.favorite"));
        }
    }

    private readonly record struct Key(
        ItemSlot Item,
        int Slot,
        ItemSlot Compared,
        int Language,
        FoodCatalog? Foods,
        (uint Head, uint Chest, uint Legs, uint Feet) Worn,
        ItemCardActions Actions,
        bool IsFavorite,
        DefinitionRegistry<ushort, SkillDefinition>? Skills);
}
