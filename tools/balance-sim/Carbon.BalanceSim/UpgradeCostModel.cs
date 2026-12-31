// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Contracts.Common;
using Carbon.Economy.Currency;
using Carbon.Economy.Enchanting;
using Carbon.Economy.Enhancement;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Items.Enhancement;
using Carbon.Primitives.Random;

namespace Carbon.BalanceSim;

/// <summary>
/// Monte Carlo cost of taking each tier's kit weapon from +0 to +10 and from no enchant to a full set of lines, with
/// the real <see cref="ForgeEnhancer"/> and <see cref="Enchanter"/>. Materials, scrolls and a destroyed item are valued
/// at base price and hours divide by <see cref="Economy.Loot.HunterIncome.GoldPerHour"/> over the tier's reference
/// band (ADR-081 D2), both as the forge and enchant balance tests do.
/// Scroll policy: a blessed scroll where the step can destroy, a ward where it can only drop a level.
/// </summary>
internal sealed class UpgradeCostModel(BalanceContent content, BalanceProfile profile)
{
    private const int MaxAttempts = 20_000;

    /// <summary>Measures every tier.</summary>
    /// <param name="ladder">Gear ladder (the kit weapon and the stage band per tier).</param>
    /// <returns>One row per tier.</returns>
    public IReadOnlyList<UpgradeCostRow> Measure(GearLadder ladder)
    {
        ArgumentNullException.ThrowIfNull(ladder);
        List<UpgradeCostRow> rows = [];
        for (int tier = 1; tier <= ladder.TierCount; tier++)
        {
            if (ladder.Kit(tier, 0) is not { } weapon)
            {
                continue;
            }

            // The last tier's reference band ends at the economy's top stage, not at the run's target.
            int bandEnd = tier < ladder.TierCount ? ladder.BandEnd(tier) : content.Economy.Config.MaxLevel;
            double incomePerHour = content.Economy.HunterIncome.GoldPerHour(ladder.RequiredLevel[tier], bandEnd);
            (double forgeGold, double attempts, double catalysts, double destroys) = this.Forge(weapon, tier);
            (double enchantGold, int lines) = this.EnchantFull(weapon, tier);
            rows.Add(new UpgradeCostRow(
                tier,
                weapon.Code,
                incomePerHour,
                forgeGold,
                attempts,
                catalysts,
                destroys,
                forgeGold / incomePerHour,
                lines,
                enchantGold,
                enchantGold / incomePerHour));
        }

        return rows;
    }

    /// <summary>Flags a tier whose +10 or full enchant takes hours outside the owner's targets.</summary>
    public static void Check(IReadOnlyList<UpgradeCostRow> upgrades, List<Violation> violations)
    {
        foreach (UpgradeCostRow row in upgrades)
        {
            (double min, double max) = row.Tier switch
            {
                <= 2 => (10d, 20d),
                <= 4 => (40d, 80d),
                _ => (120d, double.MaxValue),
            };
            if (row.ForgeHours < min || row.ForgeHours > max)
            {
                violations.Add(new Violation(Severity.Critical, "forge-grind", Invariant($"tier {row.Tier}"), Invariant($"+0 → +10 {row.Weapon} takes {row.ForgeHours:0.0} h of kill gold ({row.IncomePerHour:N0} g/h), target {min:0}–{(max == double.MaxValue ? "∞" : max.ToString("0", CultureInfo.InvariantCulture))} h")));
            }

            double minEnchant = row.Tier == 1 ? 17d : 20d;
            if (row.EnchantHours < minEnchant || row.EnchantHours > 40d)
            {
                violations.Add(new Violation(Severity.Critical, "enchant-grind", Invariant($"tier {row.Tier}"), Invariant($"a full {row.EnchantLines}-line enchant takes {row.EnchantHours:0.0} h of kill gold, target {minEnchant:0}–40 h")));
            }
        }
    }

    private (double Gold, double Attempts, double Catalysts, double Destroys) Forge(ItemCatalogEntry weapon, int tier)
    {
        ItemRules rules = content.Economy.ItemRules;
        uint catalyst = 0U;
        double gold = 0d;
        double attempts = 0d;
        double catalysts = 0d;
        double destroys = 0d;
        GameplayKey key = ProgressionSimulator.RunKey(profile.RunKey + (ulong)(tier * 1000));
        for (int trial = 0; trial < profile.UpgradeTrials; trial++)
        {
            Wallet wallet = new(1UL);
            wallet.Restore(long.MaxValue / 4, 0, 0);
            long start = wallet.Gold;
            InventoryContainer work = new(16);
            work.SetSlot(0, new ItemSlot(weapon.Id, 1, 1UL, weapon.MaxDurability));
            for (int n = 0; n < MaxAttempts; n++)
            {
                ItemSlot item = work.GetSlot(0);
                if (ItemEnhancementPolicy.GetUpgradeLevel(in item) >= ItemEnhancementPolicy.MaxUpgradeLevel ||
                    !ItemEnhancementRules.TryGetStep(rules, in item, out EnhancementStep? step))
                {
                    break;
                }

                uint protection = Protection(rules, step);
                int slot = 1;
                foreach (Items.Crafting.RecipeIngredient material in step.MaterialSpan)
                {
                    work.SetSlot(slot++, new ItemSlot(material.ItemId, material.Quantity));
                    gold += this.Price(material.ItemId) * material.Quantity;
                    if (catalyst == 0U && material.ItemId != this.Ingot(step))
                    {
                        catalyst = material.ItemId;
                    }

                    catalysts += material.ItemId == catalyst ? material.Quantity : 0;
                }

                if (protection != 0U)
                {
                    work.SetSlot(slot, new ItemSlot(protection, 1));
                    gold += this.Price(protection);
                }

                DeterministicRandom random = ForgeEnhancer.CreateRandom(key, (ulong)n, (ulong)trial, (ulong)n);
                ForgeAttempt result = ForgeEnhancer.TryEnhance(rules, wallet, work, 0, protection, ref random);
                attempts++;
                if (result.Status != OpStatus.Ok)
                {
                    throw new InvalidOperationException($"Forge refused tier {tier} at +{step.FromLevel}: {result.Status}.");
                }

                if (result.IsDestroyed)
                {
                    destroys++;
                    gold += weapon.BasePrice;
                    work.SetSlot(0, new ItemSlot(weapon.Id, 1, 1UL, weapon.MaxDurability));
                }

                for (int s = 1; s < work.Capacity; s++)
                {
                    work.SetSlot(s, ItemSlot.Empty);
                }
            }

            gold += start - wallet.Gold;
        }

        double trials = profile.UpgradeTrials;
        return (gold / trials, attempts / trials, catalysts / trials, destroys / trials);
    }

    private (double Gold, int Lines) EnchantFull(ItemCatalogEntry weapon, int tier)
    {
        ItemRules rules = content.Economy.ItemRules;
        EnchantmentCatalog catalog = rules.Enchantments;
        uint scroll = CheapestScroll(catalog, tier);
        int maxLines = catalog.GetMaxLines(tier);
        if (scroll == 0U)
        {
            return (0d, maxLines);
        }

        GameplayKey key = ProgressionSimulator.RunKey(profile.RunKey + (ulong)(tier * 7919));
        double gold = 0d;
        for (int trial = 0; trial < profile.UpgradeTrials; trial++)
        {
            Wallet wallet = new(1UL);
            wallet.Restore(long.MaxValue / 4, 0, 0);
            long start = wallet.Gold;
            InventoryContainer work = new(4);
            work.SetSlot(0, new ItemSlot(weapon.Id, 1, 1UL, weapon.MaxDurability));
            for (int n = 0; n < maxLines * 4 && work.GetSlot(0).Enchantments.Count < maxLines; n++)
            {
                work.SetSlot(1, new ItemSlot(scroll, 1));
                DeterministicRandom random = Enchanter.CreateRandom(key, (ulong)n, (ulong)trial, (ulong)n);
                EnchantAttempt attempt = Enchanter.TryApply(
                    rules, wallet, work, new EnchantOrder(0, ExpectedItemId: 0U, EnchantAction.Enchant, ScrollItemId: scroll), ref random);
                if (!attempt.IsOk)
                {
                    break;
                }

                gold += this.Price(scroll);
            }

            gold += start - wallet.Gold;
        }

        return (gold / profile.UpgradeTrials, maxLines);
    }

    /// <summary>Gets the cheapest enchant scroll that reaches <paramref name="tier"/>.</summary>
    /// <param name="catalog">Enchant catalog.</param>
    /// <param name="tier">Item tier.</param>
    /// <returns>Scroll item id, or 0.</returns>
    public static uint CheapestScroll(EnchantmentCatalog catalog, int tier)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        foreach (ScrollGrade grade in new[] { ScrollGrade.Minor, ScrollGrade.Greater, ScrollGrade.Ancient })
        {
            uint id = catalog.Scrolls.GetScrollItemId(grade);
            if (id != 0U && catalog.Scrolls.ScrollReachesTier(id, tier))
            {
                return id;
            }
        }

        return 0U;
    }

    /// <summary>Picks the scroll the simulated player spends on a forge step.</summary>
    /// <param name="rules">Item rules.</param>
    /// <param name="step">Forge step.</param>
    /// <returns>Scroll item id, or 0.</returns>
    public static uint Protection(ItemRules rules, EnhancementStep step)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(step);
        foreach (EnhancementProtection scroll in rules.Enhancement.Protections)
        {
            bool wanted = step.DestroyPermille > 0 ? scroll.PreventsDestroy : step.DowngradePermille > 0 && scroll.PreventsDowngrade && !scroll.PreventsDestroy;
            if (wanted && scroll.AppliesTo(step))
            {
                return scroll.ItemId;
            }
        }

        return 0U;
    }

    private uint Ingot(EnhancementStep step) => step.MaterialSpan[0].ItemId;

    private double Price(uint itemId) => content.Economy.Items.TryGet(itemId, out ItemCatalogEntry? item) ? item.BasePrice : 0d;

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
