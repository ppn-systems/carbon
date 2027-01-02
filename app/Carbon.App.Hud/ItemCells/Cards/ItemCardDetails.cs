// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Catalogs;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Economy;
using Carbon.App.Hud.Common.Labels;
using Carbon.App.Ui.Skin;
using Carbon.Contracts.Items.Inventory;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Repair;
using Carbon.Survival.Food;

namespace Carbon.App.Hud.ItemCells.Cards;

/// <summary>The groups of a card after its stats: enchants, gems, set, effect, wear or freshness, value, use and source.</summary>
internal static class ItemCardDetails
{
    /// <summary>Appends one line per enchantment (ADR-052).</summary>
    public static void Enchantments(ItemRules rules, in ItemSlot item, ItemCardContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        content.Group();
        for (int i = 0; i < item.Enchantments.Count; i++)
        {
            string? text = EnchantLineText.Describe(rules, item.ItemId, item.Enchantments[i]);
            if (text is not null)
            {
                content.Text(text, EnchantGlint.Violet);
            }
        }
    }

    /// <summary>Appends one line per socket (ADR-093); a loose gem says what it does in either place.</summary>
    public static void Gems(ItemRules rules, ItemArchetype def, in ItemSlot item, ItemCardContent content)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(def);
        ArgumentNullException.ThrowIfNull(content);
        content.Group();
        Gem loose = rules.Gems.GemOf(item.ItemId);
        if (loose.IsValid)
        {
            content.Text(GameText.Format("tooltip.gem_weapon", new TextArg("effect", GemText.Effect(rules, loose, inWeapon: true))), UiPalette.TextPrimary);
            content.Text(GameText.Format("tooltip.gem_armor", new TextArg("effect", GemText.Effect(rules, loose, inWeapon: false))), UiPalette.TextPrimary);
            if (loose.Level < Gem.Levels)
            {
                Gem next = Gem.Of(loose.Kind, loose.Level + 1);
                content.Group();
                content.Text(
                    GameText.Format("tooltip.gem_next", new TextArg("count", rules.Gems.CombineCount), new TextArg("gem", GemText.Name(rules, next))),
                    UiPalette.TextWarm);
                content.Text(GameText.Format("tooltip.gem_weapon", new TextArg("effect", GemText.Effect(rules, next, inWeapon: true))), UiPalette.TextMuted);
                content.Text(GameText.Format("tooltip.gem_armor", new TextArg("effect", GemText.Effect(rules, next, inWeapon: false))), UiPalette.TextMuted);
            }

            return;
        }

        int count = rules.Gems.GetSocketCount(item.ItemId);
        if (count > 0)
        {
            content.Text(
                GameText.Format("tooltip.sockets", new TextArg("open", item.Sockets.Drilled), new TextArg("max", count)),
                UiPalette.TextMuted);
        }

        for (int i = 0; i < Math.Min(count, item.Sockets.Drilled); i++)
        {
            Gem gem = item.Sockets[i];
            content.Text(
                gem.IsValid
                    ? GameText.Format("tooltip.socket", new TextArg("gem", GemText.Name(rules, gem)), new TextArg("effect", GemText.Effect(rules, gem, def.Category == ItemCategory.Weapon)))
                    : GameText.Get("tooltip.socket_empty"),
                gem.IsValid ? UiPalette.TextWarm : UiPalette.TextMuted);
        }
    }

    /// <summary>Appends what using the item grants.</summary>
    public static void Effect(ItemArchetype def, ItemCardContent content)
    {
        ArgumentNullException.ThrowIfNull(def);
        ArgumentNullException.ThrowIfNull(content);
        content.Group();
        if (!string.IsNullOrEmpty(def.GrantsStatusEffect) && def.GrantsStatusDurationSeconds > 0f)
        {
            content.Text(
                GameText.Format(
                    "tooltip.grants_status",
                    new TextArg("name", GameText.Get("status_effects." + def.GrantsStatusEffect + ".name")),
                    new TextArg("minutes", (long)MathF.Round(def.GrantsStatusDurationSeconds / 60f))),
                UiPalette.StaminaFill);
        }

        if (def.UnlocksSkillId > 0)
        {
            content.Text(GameText.Get("tooltip.skill_scroll"), UiPalette.TextPrimary);
        }

        if (def.ResetsAttributes)
        {
            content.Text(GameText.Get("tooltip.respec_consumable"), UiPalette.TextPrimary);
        }
    }

    /// <summary>Appends how worn or how fresh it is.</summary>
    public static void Condition(
        SyncedItemCatalog items, SyncedFoodCatalog? foods, ItemArchetype? def, in ItemSlot item, ItemCardContent content)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(content);
        ItemRules rules = items.Rules;
        content.Group();
        if (def is { MaxDurability: > 0f })
        {
            float max = MathF.Max(1f, Carbon.Items.Catalog.ItemEnhancementRules.GetEffectiveMaxDurability(
                rules, def, Carbon.Items.Enhancement.ItemEnhancementPolicy.GetUpgradeLevel(in item)));
            bool healthy = rules.Repair.Bands.Of(item.Durability, max) == DurabilityBand.Healthy;
            content.Stat(
                GameText.Get("tooltip.stat.durability"),
                $"{GameText.Numbers.Quantity((long)MathF.Round(item.Durability))} / {GameText.Numbers.Quantity((long)MathF.Round(max))}",
                healthy ? UiPalette.TextPrimary : DurabilityBarStyle.GetFill(rules.Repair, item.Durability, max));
        }

        if (foods is not null && foods.TryGet(items, item.ItemId, out FoodDefinition? food))
        {
            content.Text(SyncedFoodCatalog.FormatTooltip(food, item.FreshnessSeconds), UiPalette.StaminaFill);
        }
    }

    /// <summary>Appends the value of one and of the stack.</summary>
    public static void Value(ItemCatalogEntry? entry, in ItemSlot item, ItemCardContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        content.Group();
        if (entry is null || entry.BasePrice <= 0)
        {
            return;
        }

        content.Text(
            item.Quantity > 1
                ? GameText.Format(
                    "tooltip.value_stack",
                    new TextArg("price", entry.BasePrice),
                    new TextArg("total", entry.BasePrice * item.Quantity),
                    new TextArg("count", item.Quantity))
                : GameText.Format("tooltip.value", new TextArg("price", entry.BasePrice)),
            UiPalette.TextWarm);
    }

    /// <summary>Appends what the item is for and where it is found.</summary>
    public static void UseAndSource(ItemCatalogEntry? entry, ItemArchetype? def, ItemCardContent content, bool namesSources = true)
    {
        ArgumentNullException.ThrowIfNull(content);
        content.Group();

        // The localized item.<code>.hint wins; items.json actionHint is only the fallback, so items without one still get a hint.
        if (def is not null)
        {
            string hint = entry is null ? def.ActionHint : GameText.ItemHint(entry.Code, def.ActionHint);
            if (!string.IsNullOrWhiteSpace(hint))
            {
                content.Note(hint, UiPalette.TextMuted);
            }
        }

        string found = entry is null || !namesSources ? string.Empty : ItemSources.Line(entry.Code);
        if (found.Length > 0)
        {
            content.Note(found, UiPalette.TextWarm);
        }
    }
}
