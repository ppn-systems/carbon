// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Items.Inventory;
using Carbon.Economy;
using Carbon.Economy.Currency;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enhancement;
using Carbon.Items.Repair;

namespace Carbon.BalanceSim;

/// <summary>What the character may spend: the repair reserve, the spare gold and the sale of surplus materials.</summary>
internal sealed class Purse(BalanceProfile profile, GameEconomy economy, CharacterState state, BandLedger ledger)
{
    /// <summary>Units of each material kept; the rest is sold.</summary>
    public const long KeepPerMaterial = 250;

    private double _incomePerHour;

    /// <summary>Follows the income of the last hours.</summary>
    /// <param name="hours">Hours since the last call.</param>
    public void EstimateIncome(double hours) =>
        _incomePerHour = (_incomePerHour * (1d - (0.2d * hours))) + (0.2d * ledger.LastHourFaucet());

    /// <summary>Gets the gold two blacksmith repairs of a badly damaged weapon cost.</summary>
    /// <returns>Gold.</returns>
    public long WeaponRepairReserve()
    {
        ItemSlot weapon = state.Hero.Weapon;
        if (weapon.IsEmpty || !economy.ItemRules.Items.TryGet(weapon.ItemId, out ItemArchetype? arch))
        {
            return 0L;
        }

        float max = ItemEnhancementRules.GetEffectiveMaxDurability(economy.ItemRules, arch, ItemEnhancementPolicy.GetUpgradeLevel(in weapon));
        ItemSlot damagedProbe = weapon with { Durability = MathF.Max(1f, max * 0.25f) };
        return economy.ItemRules.Repair.TryQuoteFull(in damagedProbe, RepairVenue.Blacksmith, out RepairQuote quote) == RepairError.None
            ? quote.GoldFee * 2L
            : 0L;
    }

    /// <summary>Gets the gold left once the next repairs of the weapon are put aside.</summary>
    public long GoldAboveRepairs() => Math.Max(0L, state.Wallet.Gold - Math.Max(this.WeaponRepairReserve() * 3L, 600L));

    /// <summary>Gets the gold that may be spent beside the reserve: the repairs, or some hours of income.</summary>
    public long Spare() => Math.Max(0L, state.Wallet.Gold - Math.Max(this.WeaponRepairReserve(), (long)(_incomePerHour * profile.ReserveHours)));

    /// <summary>Sells the materials above what is kept.</summary>
    public void SellSurplus()
    {
        foreach ((uint id, long count) in state.Stock.Held())
        {
            if (!economy.Items.TryGet(id, out ItemCatalogEntry? item))
            {
                continue;
            }

            long keep = item.Category == ItemCategory.Resource ? KeepPerMaterial : (item.Tags.Contains("enchanting") || item.Code == "blessed_forge_scroll") ? 40L : 0L;
            long sell = count - keep;
            long price = economy.Prices.GetSellPrice(id);
            if (sell <= 0 || price <= 0)
            {
                continue;
            }

            state.Stock.Sell(id, sell);
            _ = state.Wallet.TryCredit(CurrencyKind.Gold, sell * price, CurrencyReason.VendorSale, state.Tick);
        }
    }
}
