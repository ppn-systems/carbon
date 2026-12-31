// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Items.Inventory;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Generators;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Abstractions.World;

/// <summary>
/// Why the server would not use the held item, asked before the client sends it. The server decides every use; this only
/// puts its first unmet requirement into words, in the order the server checks them.
/// </summary>
public static class ItemUseRules
{
    /// <summary>
    /// The id the potion cooldown is kept under beside the skill cooldowns (<c>ISkillWaitsView.Cooldown</c>); no skill has it.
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

        if (IsInTown(world) && !ConsumableRules.IsUsableInTown(item))
        {
            return Warning("hud.town.no_use");
        }

        if (world.Foods.TryGet(world.Items, held.ItemId, out _))
        {
            return Meal(world);
        }

        return item.UnlocksSkillId > 0 ? Scroll(world, item) : Potion(world, item);
    }

    // The war is fought in a world ruled as a town, and is open to its own blows (ADR-097).
    private static bool IsInTown(IWorldReadModel world) =>
        world.WorldKind == WorldKind.TownHub && !string.Equals(world.WorldId, WorldGeneratorFactory.WarfieldKind, StringComparison.Ordinal);

    private static bool IsTreasureMap(IWorldReadModel world, uint itemId) =>
        world.Items.Rules.ItemCatalog.TryGet(itemId, out ItemCatalogEntry? entry) && ConsumableRules.HasTag(entry, ConsumableRules.TreasureMapTag);

    private static HudNotice? Meal(IWorldReadModel world)
    {
        if (world.Needs.EatProgress >= 0f)
        {
            return Warning("hud.food.still_eating");
        }

        return world.Needs.MaxFood > 0f && world.Needs.Food / world.Needs.MaxFood >= world.Foods.FullThreshold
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

        if (world.Growth.TrainingSkillId == skill.Id)
        {
            return Warning("hud.skills.scroll_in_training");
        }

        if (!skill.IsAllowedForRace(world.Growth.RaceId))
        {
            return Warning("hud.skills.scroll_wrong_race");
        }

        SkillRankCheck next = SkillRankRequirement.Check(
            world.Progression?.Current?.SkillTraining, skill, world.Growth.GetSkillRank(skill.Id), world.LocalPlayerPower, world.IsLocalPlayerCreative);
        if (next.Verdict == SkillRankVerdict.HighestRank)
        {
            return Warning("hud.skills.scroll_max_rank");
        }

        if (world.IsLocalPlayerCreative || next.Verdict == SkillRankVerdict.NotListed)
        {
            return null;
        }

        if (next.Verdict == SkillRankVerdict.NeedsPower)
        {
            return HudNotice.Warning(GameText.Format("hud.skills.scroll_need_power", new TextArg("power", next.RequiredPower)));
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

        return held < next.ScrollCount
            ? HudNotice.Warning(GameText.Format("hud.skills.scroll_need_count", new TextArg("count", next.ScrollCount), new TextArg("held", held)))
            : null;
    }

    private static HudNotice Warning(string key) => HudNotice.Warning(GameText.Get(key));
}
