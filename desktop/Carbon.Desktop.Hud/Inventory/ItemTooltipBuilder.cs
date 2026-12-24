// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Desktop.Abstractions.World.Sources;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Ui.Skin;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Repair;
using Carbon.Items.Sockets;
using Carbon.Survival.Food;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Items.Enhancement;
using Carbon.Desktop.Abstractions.Configuration.Synced;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>
/// Builds the inventory tooltip for one slot: name with <c>+N</c> in its rarity colour, rarity and category, stats
/// scaled by enhancement, enchant lines (ADR-052), durability, freshness, value and the item hint. Lines are cached until the hovered slot or
/// its contents change, so hovering does not allocate every frame.
/// </summary>
internal sealed class ItemTooltipBuilder
{
    private readonly List<ItemTooltipLine> _lines = new(16);
    private int _slotIndex = -1;
    private ItemSlot _slot;
    private int _languageVersion = -1;
    private ushort _playerLevel;
    private FoodCatalog? _foodCatalog;
    private (uint Head, uint Chest, uint Legs, uint Feet) _worn;
    private ItemSlot _compared;
    private bool _showValue;
    private bool? _favorite;

    /// <summary>Gets the lines of the last built tooltip.</summary>
    public IReadOnlyList<ItemTooltipLine> Lines => _lines;

    /// <summary>
    /// Rebuilds the lines when <paramref name="slotIndex"/>, <paramref name="slot"/>, the worn armor in
    /// <paramref name="inventory"/> or the piece compared with changed.
    /// </summary>
    /// <returns><see langword="true"/> when the lines were rebuilt.</returns>
    public bool Update(
        SyncedItemCatalog items,
        int slotIndex,
        in ItemSlot slot,
        ushort playerLevel,
        SyncedFoodCatalog? foods = null,
        ReadOnlySpan<ItemSlot> inventory = default,
        int heldSlot = -1,
        bool showValue = true,
        bool? favorite = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        ItemSlot compared = ItemComparison.FindWorn(items.Rules, in slot, slotIndex, inventory, heldSlot);
        int languageVersion = GameText.Current.Version;
        FoodCatalog? foodCatalog = foods?.Current;
        Span<uint> ids = stackalloc uint[PlayerInventoryLayout.ArmorSlotCount];
        ItemSetTooltipLines.CopyWorn(inventory, ids);
        (uint, uint, uint, uint) worn = (ids[0], ids[1], ids[2], ids[3]);
        if (slotIndex == _slotIndex &&
            slot == _slot &&
            playerLevel == _playerLevel &&
            languageVersion == _languageVersion &&
            ReferenceEquals(foodCatalog, _foodCatalog) &&
            worn == _worn &&
            compared == _compared &&
            showValue == _showValue &&
            favorite == _favorite &&
            _lines.Count > 0)
        {
            return false;
        }

        _languageVersion = languageVersion;
        _foodCatalog = foodCatalog;
        _worn = worn;
        _compared = compared;
        _showValue = showValue;
        _favorite = favorite;
        _slotIndex = slotIndex;
        _slot = slot;
        _playerLevel = playerLevel;
        Build(items, in slot, slotIndex, playerLevel, _lines, foods, inventory, heldSlot, showValue, favorite);
        return true;
    }

    /// <summary>Builds the tooltip lines for <paramref name="slot"/> into <paramref name="output"/>.</summary>
    public static void Build(
        SyncedItemCatalog items,
        in ItemSlot slot,
        int slotIndex,
        ushort playerLevel,
        List<ItemTooltipLine> output,
        SyncedFoodCatalog? foods = null,
        ReadOnlySpan<ItemSlot> inventory = default,
        int heldSlot = -1,
        bool showValue = true,
        bool? favorite = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(output);
        output.Clear();
        if (slot.IsEmpty)
        {
            return;
        }

        ItemRules rules = items.Rules;
        byte upg = ItemEnhancementPolicy.GetUpgradeLevel(in slot);
        float mult = ItemEnhancementPolicy.GetStatMultiplier(rules, upg);
        _ = rules.ItemCatalog.TryGet(slot.ItemId, out ItemCatalogEntry? entry);
        ItemRarity rarity = entry?.Rarity ?? ItemRarity.Common;
        string name = entry is null ? rules.GetDisplayName(slot.ItemId) : GameText.ItemName(entry.Code, rules.GetDisplayName(slot.ItemId));
        _ = rules.Items.TryGet(slot.ItemId, out ItemArchetype? def);
        GameFontRole titleRole = ResolveItemTitleRole(entry?.Category ?? def?.Category ?? ItemCategory.None, rarity, upg, def?.UnlocksSkillId ?? 0);
        output.Add(new ItemTooltipLine(
            upg > 0 ? GameText.Format("inventory.enhanced_name", new TextArg("name", name), new TextArg("level", upg)) : name,
            ItemRarityColors.GetTitle(rarity),
            titleRole));

        string category = entry is null ? GameText.Get("tooltip.category.item") : CategoryName(entry.Category);
        string tier = entry is not null && entry.Tier > 0 ? "  " + GameText.Format("tooltip.tier", new TextArg("tier", entry.Tier)) : string.Empty;
        string equipped = slotIndex >= PlayerInventoryLayout.BagLimit ? "  " + GameText.Get("tooltip.equipped") : string.Empty;
        output.Add(new ItemTooltipLine(
            GameText.Format(
                "tooltip.kind",
                new TextArg("rarity", ItemRarityColors.GetName(rarity)),
                new TextArg("category", category),
                new TextArg("tier", tier),
                new TextArg("equipped", equipped)),
            UiPalette.TextMuted));

        if (def is not null)
        {
            string? stats = StatsLine(def, mult);
            if (stats is not null)
            {
                output.Add(new ItemTooltipLine(stats, UiPalette.TextPrimary, def.UnlocksSkillId > 0 || def.ResetsAttributes ? GameFontRole.Ui : GameFontRole.Numeric));
            }

            if (!string.IsNullOrEmpty(def.GrantsStatusEffect) && def.GrantsStatusDurationSeconds > 0f)
            {
                output.Add(new ItemTooltipLine(
                    GameText.Format(
                        "tooltip.grants_status",
                        new TextArg("name", GameText.Get("status_effects." + def.GrantsStatusEffect + ".name")),
                        Num("minutes", def.GrantsStatusDurationSeconds / 60f)),
                    UiPalette.StaminaFill));
            }

            if (upg > 0)
            {
                ref readonly EnhancementTierStyle tierStyle = ref EnhancementTierStyles.Get(upg);
                output.Add(new ItemTooltipLine(
                    GameText.Format(
                        "tooltip.enhanced",
                        new TextArg("level", upg),
                        new TextArg("tier", GameText.Get(tierStyle.NameKey)),
                        new TextArg("multiplier", mult.ToString("0.00", CultureInfo.InvariantCulture))),
                    tierStyle.Accent,
                    GameFontRole.Numeric));
            }

            ItemSlot compared = ItemComparison.FindWorn(rules, in slot, slotIndex, inventory, heldSlot);
            float wornMult = ItemEnhancementPolicy.GetStatMultiplier(rules, ItemEnhancementPolicy.GetUpgradeLevel(in compared));
            ItemComparison.Append(rules, in slot, in compared, mult, wornMult, output);
            AddEnchantLines(rules, in slot, def, playerLevel, output);
            AddSocketLines(rules, in slot, def, output);
            ItemSetTooltipLines.Append(rules, slot.ItemId, slotIndex, inventory, output);

            if (def.MaxDurability > 0f)
            {
                float max = MathF.Max(1f, ItemEnhancementPolicy.GetEffectiveMaxDurability(rules, def, upg));
                string text = GameText.Format("tooltip.durability", Num("value", slot.Durability), Num("max", max));
                DurabilityBand band = rules.Repair.GetDurabilityBand(slot.Durability, max);
                output.Add(new ItemTooltipLine(text, band == DurabilityBand.Healthy ? UiPalette.TextMuted : DurabilityBarStyle.GetFill(rules.Repair, slot.Durability, max), GameFontRole.Numeric));
            }
        }

        if (foods is not null && foods.TryGet(items, slot.ItemId, out FoodDefinition? food))
        {
            output.Add(new ItemTooltipLine(SyncedFoodCatalog.FormatTooltip(food, slot.FreshnessSeconds), UiPalette.StaminaFill, GameFontRole.Numeric));
        }

        if (showValue && entry is not null && entry.BasePrice > 0)
        {
            string value = slot.Quantity > 1
                ? GameText.Format(
                    "tooltip.value_stack",
                    new TextArg("price", entry.BasePrice),
                    new TextArg("total", entry.BasePrice * slot.Quantity),
                    new TextArg("count", slot.Quantity))
                : GameText.Format("tooltip.value", new TextArg("price", entry.BasePrice));
            output.Add(new ItemTooltipLine(value, UiPalette.TextWarm, GameFontRole.Numeric));
        }

        // The localized item.<code>.hint wins; items.json actionHint is only the fallback, so items without one still get a hint.
        if (rules.Items.TryGet(slot.ItemId, out ItemArchetype? hintDef))
        {
            string hint = entry is null ? hintDef.ActionHint : GameText.ItemHint(entry.Code, hintDef.ActionHint);
            if (!string.IsNullOrWhiteSpace(hint))
            {
                output.Add(new ItemTooltipLine(hint, UiPalette.TextMuted));
            }
        }

        string found = entry is null ? string.Empty : ItemSources.Line(entry.Code);
        if (found.Length > 0)
        {
            output.Add(new ItemTooltipLine(found, UiPalette.TextWarm));
        }

        if (favorite is { } isFavorite)
        {
            output.Add(new ItemTooltipLine(
                GameText.Get(isFavorite ? "inventory.favorite.marked" : "inventory.favorite.hint"),
                isFavorite ? UiPalette.TextWarm : UiPalette.TextMuted));
        }
    }

    /// <summary>
    /// Gets one line saying what <paramref name="itemId"/> does: its stats or restore values, else its food value, else
    /// its hint. Empty when the item has none.
    /// </summary>
    /// <param name="items">Item tables.</param>
    /// <param name="itemId">Item id.</param>
    /// <param name="foods">Food tables, or <see langword="null"/>.</param>
    public static string Summary(SyncedItemCatalog items, uint itemId, SyncedFoodCatalog? foods)
    {
        ArgumentNullException.ThrowIfNull(items);
        ItemRules rules = items.Rules;
        _ = rules.Items.TryGet(itemId, out ItemArchetype? def);
        string? stats = def is null ? null : StatsLine(def, 1f);
        if (stats is not null)
        {
            return stats;
        }

        if (foods is not null && foods.TryGet(items, itemId, out FoodDefinition? food))
        {
            return SyncedFoodCatalog.FormatTooltip(food, 0f);
        }

        if (def is null || !rules.ItemCatalog.TryGet(itemId, out ItemCatalogEntry? entry))
        {
            return string.Empty;
        }

        return GameText.ItemHint(entry.Code, def.ActionHint);
    }

    private static string? StatsLine(ItemArchetype def, float mult) =>
        def.Category switch
        {
            ItemCategory.Weapon => GameText.Format("tooltip.weapon", Num("damage", def.BaseDamage * mult), Num("range", def.AttackRange)) +
                (def.BonusMana > 0f ? "  " + GameText.Format("tooltip.bonus_mp", Num("value", def.BonusMana * mult)) : string.Empty),
            ItemCategory.Armor => GameText.Format("tooltip.armor", Num("defense", def.ArmorDefense * mult)) +
                (def.BonusHealth > 0f ? "  " + GameText.Format("tooltip.bonus_hp", Num("value", def.BonusHealth * mult)) : string.Empty) +
                (def.BonusMana > 0f ? "  " + GameText.Format("tooltip.bonus_mp", Num("value", def.BonusMana * mult)) : string.Empty),
            ItemCategory.Tool => GameText.Format("tooltip.tool", new TextArg("tier", def.HarvestTier), Num("damage", def.BaseDamage * mult)),
            ItemCategory.Consumable when def.UnlocksSkillId > 0 =>
                GameText.Get("tooltip.skill_scroll"),
            ItemCategory.Consumable when def.ResetsAttributes =>
                GameText.Get("tooltip.respec_consumable"),
            ItemCategory.Consumable when def.HealHealth > 0f || def.RestoreMana > 0f || def.RestoreStamina > 0f =>
                GameText.Format("tooltip.restores", Num("hp", def.HealHealth), Num("mp", def.RestoreMana), Num("st", def.RestoreStamina)),
            ItemCategory.Accessory => AccessoryLine(def, mult),
            ItemCategory.None or ItemCategory.Resource or ItemCategory.Consumable or ItemCategory.Placeable or ItemCategory.Quest or _ => null,
        };

    // The stats CharacterStatCalculator applies from an accessory slot; a piece with none keeps the slot description.
    private static string AccessoryLine(ItemArchetype def, float mult)
    {
        string line = def.ArmorDefense > 0f ? GameText.Format("tooltip.armor", Num("defense", def.ArmorDefense * mult)) : string.Empty;
        if (def.BonusHealth > 0f)
        {
            line = Join(line, GameText.Format("tooltip.bonus_hp", Num("value", def.BonusHealth * mult)));
        }

        if (def.BonusMana > 0f)
        {
            line = Join(line, GameText.Format("tooltip.bonus_mp", Num("value", def.BonusMana * mult)));
        }

        return line.Length > 0 ? line : GameText.Get("tooltip.accessory");
    }

    private static string Join(string line, string part) => line.Length == 0 ? part : line + "  " + part;

    // One line per enchantment (ADR-052), e.g. "Keen Edge III (+6% damage)", greyed with a note below the required level.
    private static void AddEnchantLines(ItemRules rules, in ItemSlot slot, ItemArchetype def, ushort playerLevel, List<ItemTooltipLine> output)
    {
        int count = slot.Enchantments.Count;
        if (count == 0)
        {
            return;
        }

        bool active = playerLevel >= def.RequiredLevel;
        for (int i = 0; i < count; i++)
        {
            string? text = EnchantLineText.Describe(rules, slot.ItemId, slot.Enchantments[i]);
            if (text is not null)
            {
                output.Add(new ItemTooltipLine(text, active ? EnchantGlint.Violet : UiPalette.TextMuted));
            }
        }

        if (!active)
        {
            output.Add(new ItemTooltipLine(GameText.Get("enchanting.tooltip.inactive"), UiPalette.DangerBorder));
        }
    }

    // One line per socket of a piece (ADR-093); a loose gem tells what it does in either place.
    private static void AddSocketLines(ItemRules rules, in ItemSlot slot, ItemArchetype def, List<ItemTooltipLine> output)
    {
        Gem loose = Gem.FromItem(slot.ItemId);
        if (loose.IsValid)
        {
            output.Add(new ItemTooltipLine(GameText.Format("tooltip.gem_weapon", new TextArg("effect", GemText.Effect(rules, loose, inWeapon: true))), UiPalette.TextPrimary));
            output.Add(new ItemTooltipLine(GameText.Format("tooltip.gem_armor", new TextArg("effect", GemText.Effect(rules, loose, inWeapon: false))), UiPalette.TextPrimary));
            return;
        }

        int count = rules.Gems.GetSocketCount(slot.ItemId);
        for (int i = 0; i < count; i++)
        {
            Gem gem = slot.Sockets[i];
            output.Add(gem.IsValid
                ? new ItemTooltipLine(
                    GameText.Format("tooltip.socket", new TextArg("gem", GemText.Name(gem)), new TextArg("effect", GemText.Effect(rules, gem, def.Category == ItemCategory.Weapon))),
                    UiPalette.TextWarm)
                : new ItemTooltipLine(GameText.Get("tooltip.socket_empty"), UiPalette.TextMuted));
        }
    }

    private static GameFontRole ResolveItemTitleRole(ItemCategory category, ItemRarity rarity, byte upgradeLevel, ushort unlocksSkillId)
    {
        if (category == ItemCategory.Quest)
        {
            return GameFontRole.Display;
        }

        if (unlocksSkillId > 0 || rarity >= ItemRarity.Rare || upgradeLevel >= 5)
        {
            return GameFontRole.Arcane;
        }

        return GameFontRole.Ui;
    }

    private static TextArg Num(string name, float value) => new(name, (long)MathF.Round(value));

    private static string CategoryName(ItemCategory category) => category switch
    {
        ItemCategory.Resource => GameText.Get("tooltip.category.material"),
        ItemCategory.Consumable => GameText.Get("tooltip.category.consumable"),
        ItemCategory.Tool => GameText.Get("tooltip.category.tool"),
        ItemCategory.Weapon => GameText.Get("tooltip.category.weapon"),
        ItemCategory.Armor => GameText.Get("tooltip.category.armor"),
        ItemCategory.Accessory => GameText.Get("tooltip.category.accessory"),
        ItemCategory.Placeable => GameText.Get("tooltip.category.placeable"),
        ItemCategory.Quest => GameText.Get("tooltip.category.quest"),
        ItemCategory.None or _ => GameText.Get("tooltip.category.item"),
    };
}
