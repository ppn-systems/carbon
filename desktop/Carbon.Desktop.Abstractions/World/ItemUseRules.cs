// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities;
using System;
using System.Collections.Generic;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Formatting;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Progression.Config;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Abstractions.World;

/// <summary>
/// Why the server would not use the held item, asked before the client sends it. The server decides every use; this only
/// puts its first unmet requirement into words, in the order the server checks them.
/// </summary>
public static class ItemUseRules
{
    /// <summary>
    /// The id the potion cooldown is kept under beside the skill cooldowns (<c>GetSkillCooldown</c>); no skill has it.
    /// </summary>
    public const ushort PotionWaitId = AbilityInputEncoding.PotionCooldownId;

    /// <summary>Whether the potion cooldown holds back <paramref name="itemId"/>: a consumable that is no meal and no firework.</summary>
    public static bool WaitsForPotionCooldown(IWorldInventoryView world, uint itemId)
    {
        ArgumentNullException.ThrowIfNull(world);
        return WaitsForPotionCooldown(world.Items, world.Foods, itemId);
    }

    /// <inheritdoc cref="WaitsForPotionCooldown(IWorldInventoryView, uint)"/>
    public static bool WaitsForPotionCooldown(SyncedItemCatalog items, SyncedFoodCatalog foods, uint itemId)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(foods);
        return itemId != 0U && items.Rules.Items.TryGet(itemId, out ItemArchetype? item) &&
            item.Category == ItemCategory.Consumable && item.Firework == 0 && !foods.TryGet(items, itemId, out _);
    }

    /// <summary>Gets the seconds the next consumable waits after <paramref name="itemId"/> is used; 0 for none.</summary>
    public static float WaitAfter(SyncedItemCatalog items, SyncedFoodCatalog foods, uint itemId) =>
        WaitsForPotionCooldown(items, foods, itemId) &&
        items.Rules.Items.TryGet(itemId, out ItemArchetype? item) && items.Rules.ItemCatalog.TryGet(itemId, out ItemCatalogEntry? entry)
            ? ConsumableCooldown.SecondsAfter(ConsumableRules.UseOf(item, entry))
            : 0f;

    /// <summary>Gets the notice that says why <paramref name="held"/> cannot be used now, or <see langword="null"/> to send it.</summary>
    public static HudNotice? Refusal(IWorldReadModel world, in ItemSlot held)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (held.IsEmpty || !world.Items.Rules.Items.TryGet(held.ItemId, out ItemArchetype? item) || item.Category != ItemCategory.Consumable)
        {
            return null;
        }

        if (item.Firework > 0)
        {
            return null;
        }

        // The server keeps the map and starts no wait in another world, and has no words for it.
        if (world.WorldKind != WorldKind.Overworld && IsTreasureMap(world, held.ItemId))
        {
            return Warning("treasure.overworld_only");
        }

        if (world.Foods.TryGet(world.Items, held.ItemId, out _))
        {
            return Meal(world);
        }

        return item.UnlocksSkillId > 0 ? Scroll(world, item) : Potion(world, item);
    }

    private static bool IsTreasureMap(IWorldReadModel world, uint itemId) =>
        world.Items.Rules.ItemCatalog.TryGet(itemId, out ItemCatalogEntry? entry) && ConsumableRules.HasTag(entry, ConsumableRules.TreasureMapTag);

    private static HudNotice? Meal(IWorldReadModel world)
    {
        if (world.LocalPlayerEatProgress >= 0f)
        {
            return Warning("hud.food.still_eating");
        }

        return world.LocalPlayerMaxFood > 0f && world.LocalPlayerFood / world.LocalPlayerMaxFood >= world.Foods.FullThreshold
            ? Warning("hud.food.too_full")
            : null;
    }

    // Refused only when the server would spend it for nothing: a granted status always counts, a cleanse only against an
    // effect the player has. An item with none of these does something else, which only the server can judge.
    private static HudNotice? Potion(IWorldReadModel world, ItemArchetype potion)
    {
        bool heals = potion.HealHealth > 0f;
        bool mana = potion.RestoreMana > 0f;
        bool stamina = potion.RestoreStamina > 0f;
        bool cleanses = potion.CleansesStatusEffects.Count > 0;
        if ((!heals && !mana && !stamina && !cleanses) || !string.IsNullOrEmpty(potion.GrantsStatusEffect))
        {
            return null;
        }

        return (heals && world.LocalPlayerHealth < world.LocalPlayerMaxHealth) ||
               (mana && world.LocalPlayerMana < world.LocalPlayerMaxMana) ||
               (stamina && world.LocalPlayerStamina < world.LocalPlayerMaxStamina) ||
               (cleanses && HasAny(world, potion.CleansesStatusEffects))
            ? null
            : HudNotice.Info(GameText.Get("hud.vitals_full"));
    }

    private static bool HasAny(IWorldReadModel world, IReadOnlyList<string> keys)
    {
        IReadOnlyList<LocalStatusEffect> effects = world.LocalStatusEffects;
        for (int i = 0; i < keys.Count; i++)
        {
            if (!world.StatusEffectDefinitions.TryGetByKey(keys[i], out StatusEffectDefinition definition))
            {
                continue;
            }

            for (int e = 0; e < effects.Count; e++)
            {
                if (effects[e].EffectId == definition.Id)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static HudNotice? Scroll(IWorldReadModel world, ItemArchetype scroll)
    {
        if (!world.Skills.Current.TryGet(scroll.UnlocksSkillId, out SkillDefinition? skill))
        {
            return null;
        }

        if (world.LocalTrainingSkillId == skill.Id)
        {
            return Warning("hud.skills.scroll_in_training");
        }

        if (!skill.IsAllowedForRace(world.LocalPlayerRaceId))
        {
            return Warning("hud.skills.scroll_wrong_race");
        }

        byte rank = world.GetSkillRank(skill.Id);
        if (rank >= skill.MaxRank)
        {
            return Warning("hud.skills.scroll_max_rank");
        }

        ProgressionConfig? config = world.Progression.Current;
        if (world.IsLocalPlayerCreative || config is null ||
            !config.SkillTraining.TryGetScaled((byte)(rank + 1), skill.TrainingTier, out ulong power, out _, out _, out _, out int cost))
        {
            return null;
        }

        if (world.LocalPlayerPower < power)
        {
            return HudNotice.Warning(GameText.Format("hud.skills.scroll_need_power", new TextArg("power", PowerNumberFormatter.FormatExact(power))));
        }

        int held = 0;
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            ItemSlot slot = world.GetInventorySlot(i);
            if (!slot.IsEmpty && slot.ItemId == scroll.Id)
            {
                held += slot.Quantity;
            }
        }

        return held < cost
            ? HudNotice.Warning(GameText.Format("hud.skills.scroll_need_count", new TextArg("count", cost), new TextArg("held", held)))
            : null;
    }

    private static HudNotice Warning(string key) => HudNotice.Warning(GameText.Get(key));
}
