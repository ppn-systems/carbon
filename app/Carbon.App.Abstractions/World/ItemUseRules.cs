// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.App.Abstractions.Catalogs;
using Carbon.App.Abstractions.Hud;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.StatusEffects;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Social;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Duels;
using Carbon.Contracts.Items.Inventory;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Worlds;
using Carbon.Progression.Skills;

namespace Carbon.App.Abstractions.World;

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

    /// <summary>Whether the potion cooldown holds back <paramref name="itemId"/>: a consumable that is no meal, firework or bag.</summary>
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
            item.Category == ItemCategory.Consumable && item.Firework == 0 && item.Charge is null && item.BagPlaces == 0 && !foods.TryGet(items, itemId, out _);
    }

    /// <summary>Gets the seconds the next consumable waits after <paramref name="itemId"/> is used; 0 for none.</summary>
    public static float WaitAfter(SyncedItemCatalog items, SyncedFoodCatalog foods, uint itemId) =>
        WaitsForPotionCooldown(items, foods, itemId) &&
        items.Rules.Items.TryGet(itemId, out ItemArchetype? item) && items.Rules.ItemCatalog.TryGet(itemId, out ItemCatalogEntry? entry)
            ? ConsumableCooldown.SecondsAfter(ConsumableRules.UseOf(item, entry))
            : 0f;

    /// <summary>Gets the notice that says why <paramref name="held"/> cannot be used now, or <see langword="null"/> to send it.</summary>
    public static HudNotice? Refusal(
        IWorldInventoryView inventory, IWorldTerrainView terrain, IWorldCombatView combat, in ItemSlot held, DuelView? duel = null)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(terrain);
        ArgumentNullException.ThrowIfNull(combat);
        if (held.IsEmpty || !inventory.Items.Rules.Items.TryGet(held.ItemId, out ItemArchetype? item) || item.Category != ItemCategory.Consumable)
        {
            return null;
        }

        if (item.Firework > 0)
        {
            return null;
        }

        if (item.BagPlaces > 0)
        {
            return Bag(inventory, in held, item);
        }

        // The server keeps the map and starts no wait in another world, and has no words for it.
        if (terrain.WorldKind != WorldKind.Overworld && IsTreasureMap(inventory, held.ItemId))
        {
            return Warning("treasure.overworld_only");
        }

        if (IsInTown(terrain) && !ConsumableRules.IsUsableInTown(item))
        {
            return Warning("hud.town.no_use");
        }

        if (item.Charge is not null)
        {
            return Charge(terrain, duel);
        }

        if (inventory.Foods.TryGet(inventory.Items, held.ItemId, out _))
        {
            return Meal(inventory, combat);
        }

        return item.UnlocksSkillId > 0 ? Scroll(inventory, combat, item) : Potion(combat, item);
    }

    // The server opens no bag without room for the most that can come out (ADR-230 D3).
    private static HudNotice? Bag(IWorldInventoryView inventory, in ItemSlot held, ItemArchetype bag)
    {
        int empty = 0;
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (inventory.GetInventorySlot(i).IsEmpty)
            {
                empty++;
            }
        }

        return ItemBagRoom.Fits(empty, held.Quantity, bag.BagPlaces)
            ? null
            : HudNotice.Warning(GameText.Format("hud.bag.no_room", new TextArg("count", bag.BagPlaces)));
    }

    // The server sets none down from a saddle or a boat either; taking the charge in hand leaves them.
    private static HudNotice? Charge(IWorldTerrainView terrain, DuelView? duel)
    {
        if (ArenaWorlds.Contains(terrain.WorldId))
        {
            return Warning("hud.charge.not_here");
        }

        if (duel is { Phase: DuelPhase.Countdown or DuelPhase.Fighting })
        {
            return Warning("hud.charge.not_in_duel");
        }

        return terrain.Hazards.Charges.IsOwnBurning ? Warning("hud.charge.still_burning") : null;
    }

    // The war is fought in a world ruled as a town, and is open to its own blows (ADR-097).
    private static bool IsInTown(IWorldTerrainView terrain) =>
        terrain.WorldKind == WorldKind.TownHub && !string.Equals(terrain.WorldId, WorldGeneratorKinds.Warfield, StringComparison.Ordinal);

    private static bool IsTreasureMap(IWorldInventoryView inventory, uint itemId) =>
        inventory.Items.Rules.ItemCatalog.TryGet(itemId, out ItemCatalogEntry? entry) && ConsumableRules.HasTag(entry, ConsumableRules.TreasureMapTag);

    private static HudNotice? Meal(IWorldInventoryView inventory, IWorldCombatView combat)
    {
        if (combat.Needs.EatProgress >= 0f)
        {
            return Warning("hud.food.still_eating");
        }

        return combat.Needs.MaxFood > 0f && combat.Needs.Food / combat.Needs.MaxFood >= inventory.Foods.FullThreshold
            ? Warning("hud.food.too_full")
            : null;
    }

    // Refused only when the server would spend it for nothing: a granted status always counts, a cleanse only against an
    // effect the player has. An item with none of these does something else, which only the server can judge.
    private static HudNotice? Potion(IWorldCombatView combat, ItemArchetype potion)
    {
        bool heals = potion.HealHealth > 0f;
        bool mana = potion.RestoreMana > 0f;
        bool stamina = potion.RestoreStamina > 0f;
        bool cleanses = potion.CleansesStatusEffects.Count > 0;
        if ((!heals && !mana && !stamina && !cleanses) || !string.IsNullOrEmpty(potion.GrantsStatusEffect))
        {
            return null;
        }

        return (heals && combat.LocalPlayerHealth < combat.LocalPlayerMaxHealth) ||
               (mana && combat.LocalPlayerMana < combat.LocalPlayerMaxMana) ||
               (stamina && combat.LocalPlayerStamina < combat.LocalPlayerMaxStamina) ||
               (cleanses && HasAny(combat, potion.CleansesStatusEffects))
            ? null
            : HudNotice.Info(GameText.Get("hud.vitals_full"));
    }

    private static bool HasAny(IWorldCombatView combat, IReadOnlyList<string> keys)
    {
        IReadOnlyList<LocalStatusEffect> effects = combat.LocalStatusEffects;
        for (int i = 0; i < keys.Count; i++)
        {
            if (!combat.StatusEffectDefinitions.TryGetByKey(keys[i], out StatusEffectDefinition definition))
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

    private static HudNotice? Scroll(IWorldInventoryView inventory, IWorldCombatView combat, ItemArchetype scroll)
    {
        if (!combat.Skills.Current.TryGet(scroll.UnlocksSkillId, out SkillDefinition? skill))
        {
            return null;
        }

        if (combat.Growth.TrainingSkillId == skill.Id)
        {
            return Warning("hud.skills.scroll_in_training");
        }

        if (!skill.IsAllowedForRace(combat.Growth.RaceId))
        {
            return Warning("hud.skills.scroll_wrong_race");
        }

        SkillRankCheck next = SkillRankRequirement.Check(
            combat.Progression?.Current?.SkillTraining, skill, combat.Growth.GetSkillRank(skill.Id), combat.LocalPlayerPower, combat.IsLocalPlayerCreative);
        if (next.Verdict == SkillRankVerdict.HighestRank)
        {
            return Warning("hud.skills.scroll_max_rank");
        }

        if (combat.IsLocalPlayerCreative || next.Verdict == SkillRankVerdict.NotListed)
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
            ItemSlot slot = inventory.GetInventorySlot(i);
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
