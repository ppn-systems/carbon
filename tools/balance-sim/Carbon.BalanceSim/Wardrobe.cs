// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.BalanceSim;

/// <summary>What the character wears: the tier of each slot, the upgrades it can pay for, its accessories and a lost weapon.</summary>
internal sealed class Wardrobe(
    BalanceProfile profile,
    GameEconomy economy,
    GearLadder ladder,
    CraftPlanner planner,
    CharacterState state,
    Purse purse,
    Workshop workshop,
    FarmPlan farmPlan)
{
    private readonly ItemCatalogEntry[][] _accessoriesByTier = BuildAccessoriesByTier(economy.Items, ladder.TierCount);
    private readonly int[] _slotTier = new int[GearLadder.Slots.Length];
    private readonly int[] _slotBest = new int[GearLadder.Slots.Length];
    private readonly int[] _accessoryTier = new int[2];
    private readonly int[] _affordable = new int[ladder.TierCount + 1];
    private readonly int[] _firstPiece = new int[ladder.TierCount + 1];
    private readonly int[] _complete = new int[ladder.TierCount + 1];
    private readonly double[] _completeHours = new double[ladder.TierCount + 1];
    private readonly int[] _skipped = new int[ladder.TierCount + 1];

    /// <summary>Gets the tier of the weapon worn, or 0.</summary>
    public int WeaponTier => _slotTier[0];

    /// <summary>Gets the lowest tier worn.</summary>
    public int LowestWorn => _slotTier.Min();

    /// <summary>Gets the lowest of the best tiers each slot has reached.</summary>
    public int LowestBest => _slotBest.Min();

    /// <summary>Gets whether the whole kit of the best weapon tier is worn: forging and enchanting go all the way then.</summary>
    public bool KitDone => _slotTier[0] > 0 && _slotTier[0] >= _slotBest[0] && _slotTier.Min() >= _slotTier[0];

    private bool PrefersPhysical => profile.AttributeSplit.Count < 4 || profile.AttributeSplit[2] >= profile.AttributeSplit[3];

    /// <summary>Gets the tier of the piece in a slot, or 0.</summary>
    /// <param name="slotIndex">Index into <see cref="GearLadder.Slots"/>.</param>
    /// <returns>Tier.</returns>
    public int TierOf(int slotIndex) => _slotTier[slotIndex];

    /// <summary>Gets the next tier a slot works towards.</summary>
    /// <param name="slotIndex">Index into <see cref="GearLadder.Slots"/>.</param>
    /// <param name="targetKitTier">Tier of the kit being completed.</param>
    /// <returns>Tier.</returns>
    public int NextTier(int slotIndex, int targetKitTier) => _slotTier[slotIndex] == 0
        ? Math.Max(1, Math.Min(targetKitTier, _slotBest[slotIndex]))
        : _slotTier[slotIndex] + 1;

    /// <summary>Gets the pieces of a tier for a slot, the ones that suit the build first.</summary>
    /// <param name="tier">Tier.</param>
    /// <param name="slotIndex">Index into <see cref="GearLadder.Slots"/>.</param>
    /// <returns>The pieces.</returns>
    public IReadOnlyList<ItemCatalogEntry> Candidates(int tier, int slotIndex)
    {
        IReadOnlyList<ItemCatalogEntry> candidates = ladder.Candidates(tier, slotIndex);
        return slotIndex == 0 && this.PrefersPhysical
            ? [.. candidates.OrderByDescending(c => (c.Capabilities & ToolCapabilities.MagicFocus) == 0)]
            : candidates;
    }

    /// <summary>Takes a broken or destroyed weapon out of the hand.</summary>
    public void LoseWeapon()
    {
        _slotTier[0] = 0;
        state.Equip(CharacterLoadout.WeaponSlot, ItemSlot.Empty);
    }

    /// <summary>Gets the report row of a tier.</summary>
    /// <param name="tier">Tier.</param>
    /// <param name="forgeTargetLevel">Level at which the weapon reached the forge target.</param>
    /// <param name="fullEnchantLevel">Level at which the weapon was fully enchanted.</param>
    /// <returns>Row.</returns>
    public GearTierRow Row(int tier, int forgeTargetLevel, int fullEnchantLevel) => new(
        tier, ladder.RequiredLevel[tier], ladder.BandEnd(tier), _affordable[tier], _firstPiece[tier], _complete[tier], _completeHours[tier], _skipped[tier], forgeTargetLevel, fullEnchantLevel);

    /// <summary>Wears the best gear the character can pay for now.</summary>
    public void UpgradeGear()
    {
        int level = state.Hero.Level;
        bool changed = false;
        if (_slotTier[0] == 0 && _slotBest[0] > 0)
        {
            this.RecoverBrokenWeapon();
        }

        this.RecordAffordableKits();
        int targetKitTier = Math.Min(ladder.TierCount, _slotBest.Min() + 1);
        for (int s = 0; s < GearLadder.Slots.Length; s++)
        {
            // ADR-080 retired level locks: the player wears the highest tier it can pay for now. It farms only for the next
            // piece of the lowest kit (1 -> 2 -> ... -> 6), and recovers a broken weapon at once.
            int nextTier = this.NextTier(s, targetKitTier);
            for (int tier = ladder.TierCount; tier >= nextTier; tier--)
            {
                if (this.TryWear(s, tier, farm: tier == nextTier && nextTier <= targetKitTier))
                {
                    changed = true;
                    break;
                }
            }
        }

        if (!changed)
        {
            return;
        }

        int worst = _slotBest.Min();
        for (int tier = 1; tier <= worst; tier++)
        {
            if (_complete[tier] == 0)
            {
                _complete[tier] = level;
                _completeHours[tier] = state.Seconds / 3600d;
            }
        }
    }

    // Buys or crafts the first piece of a tier the character can pay for now and wears it. A tier passed on the way to it
    // that was never worn counts as skipped. When farming, the missing materials of the best piece are queued.
    private bool TryWear(int slotIndex, int tier, bool farm)
    {
        IReadOnlyList<ItemCatalogEntry> candidates = ladder.Candidates(tier, slotIndex);
        if (slotIndex == 0 && this.PrefersPhysical)
        {
            // A higher focus is no upgrade for a build that fights with steel or bow.
            candidates = [.. candidates.Where(c => (c.Capabilities & ToolCapabilities.MagicFocus) == 0)];
        }

        int level = state.Hero.Level;
        bool wanted = false;
        foreach (ItemCatalogEntry item in candidates)
        {
            // Keep enough gold to repair the active weapon unless we are replacing the weapon itself.
            long repairCushion = slotIndex == 0 ? 0L : purse.WeaponRepairReserve();
            if (!workshop.TryBuy([(item.Id, 1L)], level, repairCushion, farmMissing: farm && !wanted, keepReserve: farm))
            {
                if (farm && !wanted)
                {
                    farmPlan.QueueAllMissing(item.Id);
                }

                wanted = true;
                continue;
            }

            for (int skipped = _slotBest[slotIndex] + 1; skipped < tier; skipped++)
            {
                _skipped[skipped]++;
            }

            _slotTier[slotIndex] = tier;
            _slotBest[slotIndex] = Math.Max(_slotBest[slotIndex], tier);
            state.Equip(CharacterLoadout.SlotOf(GearLadder.Slots[slotIndex]), new ItemSlot(item.Id, 1, state.NextInstance(), item.MaxDurability));
            if (_firstPiece[tier] == 0)
            {
                _firstPiece[tier] = level;
            }

            return true;
        }

        return false;
    }

    // The first stage at which the wallet and the stock could pay the whole kit at once.
    private void RecordAffordableKits()
    {
        for (int tier = 1; tier <= ladder.TierCount; tier++)
        {
            if (_affordable[tier] != 0)
            {
                continue;
            }

            List<(uint, long)> kit = [];
            for (int s = 0; s < GearLadder.Slots.Length; s++)
            {
                if (ladder.Kit(tier, s) is { } piece)
                {
                    kit.Add((piece.Id, 1L));
                }
            }

            if (planner.TryPlan(state.Stock, kit, state.Hero.Level, out CraftPlan plan) && plan.Gold <= state.Wallet.Gold)
            {
                _affordable[tier] = state.Hero.Level;
            }
        }
    }

    /// <summary>Makes better accessories from what is stocked.</summary>
    public void UpgradeAccessories()
    {
        int[] slots = [PlayerInventoryLayout.Accessory1Slot, PlayerInventoryLayout.Accessory2Slot];
        for (int a = 0; a < slots.Length; a++)
        {
            for (int tier = _accessoryTier[a] + 1; tier <= ladder.TierCount; tier++)
            {
                bool equipped = false;
                foreach (ItemCatalogEntry item in _accessoriesByTier[tier])
                {
                    // Craft accessories from stocked drops & gold ingots without diverting weapon/armour farming.
                    if (!workshop.TryBuyFromStock([(item.Id, 1L)], spareGoldOnly: true, resourceFloor: _slotTier.Min() >= ladder.TierCount ? 0L : Workshop.SurplusCraftFloor))
                    {
                        continue;
                    }

                    _accessoryTier[a] = tier;
                    state.Equip(slots[a], new ItemSlot(item.Id, 1, state.NextInstance(), item.MaxDurability));
                    equipped = true;
                    break;
                }

                if (!equipped)
                {
                    break;
                }
            }
        }
    }

    /// <summary>Replaces a lost weapon with the best one the character can make.</summary>
    public void RecoverBrokenWeapon()
    {
        for (int tier = Math.Max(1, _slotBest[0]); tier >= 1; tier--)
        {
            IReadOnlyList<ItemCatalogEntry> candidates = this.Candidates(tier, 0);

            foreach (ItemCatalogEntry weapon in candidates)
            {
                if (workshop.TryBuy([(weapon.Id, 1L)], state.Hero.Level, 0L, farmMissing: false))
                {
                    _slotTier[0] = tier;
                    _slotBest[0] = Math.Max(_slotBest[0], tier);
                    state.Equip(CharacterLoadout.WeaponSlot, new ItemSlot(weapon.Id, 1, state.NextInstance(), weapon.MaxDurability));
                    return;
                }
            }
        }
    }

    /// <summary>Gets the worn tiers, slot by slot.</summary>
    public string GearText() => string.Join('/', _slotTier.Select(t => t.ToString(CultureInfo.InvariantCulture)));

    private static ItemCatalogEntry[][] BuildAccessoriesByTier(ItemCatalog items, int tierCount)
    {
        ItemCatalogEntry[] all = [.. items.All.ToArray().Where(i => i.Category == ItemCategory.Accessory)];
        ItemCatalogEntry[][] result = new ItemCatalogEntry[tierCount + 1][];
        for (int tier = 1; tier <= tierCount; tier++)
        {
            result[tier] = [.. all.Where(i => i.Tier == tier).OrderByDescending(GearLadder.StatBudget).ThenByDescending(i => i.BasePrice)];
        }

        return result;
    }
}
