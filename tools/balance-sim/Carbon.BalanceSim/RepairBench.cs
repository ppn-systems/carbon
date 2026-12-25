// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Common;
using Carbon.Economy;
using Carbon.Economy.Currency;
using Carbon.Items.Catalog.Tools;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enhancement;
using Carbon.Items.Repair;

namespace Carbon.BalanceSim;

/// <summary>Weapon wear and repairs: at the blacksmith for gold, else at a station for materials (ADR-081).</summary>
internal sealed class RepairBench(BalanceProfile profile, GameEconomy economy, CharacterState state, Workshop workshop)
{
    /// <summary>Wears the weapon by a fight's strikes, repairing it on the way.</summary>
    /// <param name="fightSeconds">Length of the fight.</param>
    /// <returns><see langword="true"/> when the weapon broke because no repair could be paid.</returns>
    public bool WearWeapon(double fightSeconds)
    {
        ItemSlot weapon = state.Hero.Weapon;
        if (weapon.IsEmpty || !economy.Items.TryGet(weapon.ItemId, out ItemCatalogEntry? item) || item.MaxDurability <= 0f)
        {
            return false;
        }

        // ADR-081 (#281): real combat strike count from fight duration and attack speed, paired with tier-scaled per-strike wear in repair.json.
        int strikes = Math.Max(1, (int)Math.Ceiling(fightSeconds / (profile.BaseSwingSeconds / Math.Max(1d, state.Stats.AttackSpeedMultiplier))));
        float remainingLoss = ToolUsagePolicy.EvaluateCombatStrike(economy.ItemRules, in weapon).DurabilityLoss * strikes;
        ItemArchetype arch = economy.ItemRules.Items.TryGet(weapon.ItemId, out ItemArchetype? foundArch) ? foundArch : throw new InvalidOperationException();
        float max = ItemEnhancementPolicy.GetEffectiveMaxDurability(economy.ItemRules, arch, ItemEnhancementPolicy.GetUpgradeLevel(in weapon));
        float repairThreshold = max * (economy.Config.PlayerModel.RepairBelowPercent / 100f);
        ItemSlot worn = weapon;

        while (remainingLoss > 0f)
        {
            if (worn.Durability <= repairThreshold)
            {
                ItemSlot repaired = this.Repair(worn);
                if (repaired.Durability > worn.Durability)
                {
                    worn = repaired;
                }
            }

            float stepLoss = worn.Durability > repairThreshold
                ? Math.Min(remainingLoss, Math.Max(0.5f, worn.Durability - repairThreshold + 0.5f))
                : remainingLoss;
            DurabilityWearOutcome wear = DurabilityWear.Apply(economy.ItemRules, in worn, stepLoss);
            remainingLoss -= stepLoss;
            worn = wear.Slot;
            if (wear.Broke)
            {
                // Repairs were unaffordable: the weapon is gone; fall back immediately to the best craftable weapon so we never fight bare-handed.
                return true;
            }

            if (worn.Durability <= repairThreshold)
            {
                ItemSlot repaired = this.Repair(worn);
                if (repaired.Durability > worn.Durability)
                {
                    worn = repaired;
                }
                else if (remainingLoss > 0f)
                {
                    // Cannot pay for repair: apply all remaining wear in one final pass.
                    DurabilityWearOutcome finalWear = DurabilityWear.Apply(economy.ItemRules, in worn, remainingLoss);
                    if (finalWear.Broke)
                    {
                        return true;
                    }

                    worn = finalWear.Slot;
                    break;
                }
            }
        }

        state.Hero.Equipment.SetSlot(CharacterLoadout.WeaponSlot, worn);
        return false;
    }

    // A full repair (repair.json, ADR-028): at the blacksmith when wallet gold covers the fee (keeping scarce materials for gear),
    // else at the player's own station with the family materials it has or can make.
    private ItemSlot Repair(ItemSlot worn)
    {
        bool smithQuoted = economy.ItemRules.Repair.TryQuoteFull(in worn, RepairVenue.Blacksmith, out RepairQuote smith) == RepairError.None;
        if (smithQuoted && state.Wallet.TrySpend(CurrencyKind.Gold, smith.GoldFee, CurrencyReason.Repair, state.Tick).IsOk)
        {
            return worn with { Durability = smith.NewDurability };
        }

        if (economy.ItemRules.Repair.TryQuoteFull(in worn, RepairVenue.Station, out RepairQuote station) == RepairError.None)
        {
            List<(uint, long)> materials = [];
            for (int i = 0; i < station.MaterialCount; i++)
            {
                Items.Crafting.RecipeIngredient material = station.GetMaterial(i);
                materials.Add((material.ItemId, material.Quantity));
            }

            if (workshop.TryBuyFromStock(materials))
            {
                return worn with { Durability = station.NewDurability };
            }
        }

        return worn;
    }
}
