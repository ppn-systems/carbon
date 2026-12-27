// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Economy;
using Carbon.Economy.Currency;

namespace Carbon.BalanceSim;

/// <summary>Gets the character what it wants: out of the stockpile, by crafting or from a vendor, and pays for it.</summary>
internal sealed class Workshop(GameEconomy economy, CraftPlanner planner, CharacterState state, Purse purse, FarmPlan farmPlan)
{
    /// <summary>Units of a resource a surplus craft leaves in the stockpile.</summary>
    public const long SurplusCraftFloor = 90;

    /// <summary>Pays the fees and vendor gold of a plan and applies it to the stockpile.</summary>
    /// <param name="plan">A plan the wallet covers.</param>
    public void PayAndCommit(CraftPlan plan)
    {
        if (plan.FeeGold > 0)
        {
            _ = state.Wallet.TrySpend(CurrencyKind.Gold, plan.FeeGold, CurrencyReason.CraftingFee, state.Tick);
        }

        if (plan.VendorGold > 0)
        {
            _ = state.Wallet.TrySpend(CurrencyKind.Gold, plan.VendorGold, CurrencyReason.VendorPurchase, state.Tick);
        }

        plan.Commit();
    }

    /// <summary>Pays for and hands over the wants, buying what is missing, when the wallet covers them, the extra gold and the reserve.</summary>
    public bool TryBuy(IReadOnlyList<(uint ItemId, long Quantity)> wants, int level, long extraGold, bool farmMissing = false, bool keepReserve = true)
    {
        if (!planner.TryPlan(state.Stock, wants, level, out CraftPlan plan, allowVendorBuy: true, scoreSource: farmPlan.Score))
        {
            if (farmMissing && plan.Missing != 0U)
            {
                farmPlan.Queue(plan.Missing);
            }

            return false;
        }

        long budget = state.Wallet.Gold - extraGold;
        if (keepReserve && extraGold > 0 && !farmMissing && plan.Gold + extraGold > purse.Spare())
        {
            return false;
        }

        if (plan.Gold > budget)
        {
            // When vendor markup makes the plan unaffordable, find the underlying farmable drop or vein instead.
            if (farmMissing &&
                !planner.TryPlan(state.Stock, wants, level, out CraftPlan cheapest, allowVendorBuy: false, scoreSource: farmPlan.Score) &&
                cheapest.Missing != 0U)
            {
                farmPlan.Queue(cheapest.Missing);
            }

            return false;
        }

        this.PayAndCommit(plan);
        return true;
    }

    /// <summary>Takes the wants from the stockpile or crafts them from it, optionally with cheap vendor herbs or fuel.</summary>
    public bool TryBuyFromStock(IReadOnlyList<(uint ItemId, long Quantity)> wants, bool spareGoldOnly = false, long resourceFloor = 0L, bool allowVendorHerbs = false, long keepGold = 0L)
    {
        long goldLimit = spareGoldOnly ? this.GoldAboveWeaponRepair() : state.Wallet.Gold;
        if (!planner.TryPlan(state.Stock, wants, state.Hero.Level, out CraftPlan plan, allowVendorBuy: allowVendorHerbs) ||
            (!allowVendorHerbs && plan.VendorGold > 0) ||
            (allowVendorHerbs && plan.VendorGold > 20L) ||
            plan.Gold > goldLimit ||
            state.Wallet.Gold - plan.Gold < keepGold)
        {
            return false;
        }

        if (resourceFloor > 0L && !plan.KeepsResourceFloor(economy.Items, resourceFloor))
        {
            return false;
        }

        this.PayAndCommit(plan);
        return true;
    }

    /// <summary>Crafts one new unit into the stockpile out of spare gold and materials above the floor; a unit already held is not used.</summary>
    public bool TryCraftForStock(uint itemId, long resourceFloor)
    {
        if (!planner.TryPlanCraft(state.Stock, itemId, 1L, state.Hero.Level, out CraftPlan plan) ||
            plan.VendorGold > 0 ||
            plan.Gold > this.GoldAboveWeaponRepair() ||
            !plan.KeepsResourceFloor(economy.Items, resourceFloor))
        {
            return false;
        }

        this.PayAndCommit(plan);
        return true;
    }

    private long GoldAboveWeaponRepair() => System.Math.Max(0L, state.Wallet.Gold - System.Math.Max(purse.WeaponRepairReserve(), 150L));
}
