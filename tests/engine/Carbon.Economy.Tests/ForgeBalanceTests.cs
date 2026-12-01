// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Carbon.Contracts.Common;
using Carbon.Economy.Loot;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Items.Enhancement;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Economy.Tests;

/// <summary>
/// Forge balance against the shipped config (ADR-024, prompt #19): the +N stat curve tops out at +35%, a +10 item never
/// climbs the tier ladder (with or without a maximal legal enchant, ADR-052), the gold fee and materials scale with the
/// item tier, and reaching +10 takes the designed number of farming hours on every tier.
/// </summary>
public sealed class ForgeBalanceTests(ITestOutputHelper output)
{
    // The character level a tier's gear is used at (prompt #15: 1 / 8 / 20 / 35 / 55 / 75), as in the enchanting test.
    private static readonly int[] s_tierLevel = [1, 8, 20, 35, 55, 75];
    private static readonly string[] s_ingots = ["copper_ingot", "iron_ingot", "steel_ingot", "silverthorn_ingot", "emberite_ingot", "starfall_ingot"];
    private static readonly string[] s_catalysts = ["wolf_fang", "stone_core", "rough_gem", "matriarch_gland", "rootwarden_heart", "tempest_plume"];
    private static readonly GameEconomy s_economy = GameEconomy.LoadFromDirectory(Path.Combine(AppContext.BaseDirectory, "config"));

    private static ItemRules Rules => s_economy.ItemRules;

    private static EnhancementTable Table => Rules.Enhancement;

    private static EnchantmentCatalog Enchants => Rules.Enchantments;

    [Fact]
    public void ForgeCurve_PlusTen_Is35Percent()
    {
        ItemEnhancementPolicy.GetStatMultiplier(Rules, 0).Should().Be(1f);
        ItemEnhancementPolicy.GetStatMultiplier(Rules, 10).Should().BeApproximately(1.35f, 1e-5f, "+10 is +35% in total");
        ItemEnhancementPolicy.GetStatMultiplier(Rules, 11).Should().BeApproximately(1.35f, 1e-5f, "levels above +10 clamp");
        Table.GetDurabilityMultiplier(10).Should().BeApproximately(1.5f, 1e-5f, "max durability tops out at +50%");

        float previousGain = float.MaxValue;
        for (byte level = 1; level <= Table.MaxLevel; level++)
        {
            float gain = ItemEnhancementPolicy.GetStatMultiplier(Rules, level) - ItemEnhancementPolicy.GetStatMultiplier(Rules, (byte)(level - 1));
            gain.Should().BeGreaterThan(0f, $"+{level} still adds something");
            gain.Should().BeLessThanOrEqualTo(0.04f + 1e-5f, $"+{level} adds at most 4 points (diminishing curve)");
            if (level <= 8)
            {
                gain.Should().BeLessThanOrEqualTo(previousGain + 1e-5f, $"+{level} adds no more than +{level - 1} below the top levels");
            }

            previousGain = gain;
        }
    }

    [Fact]
    public void ForgeLadder_PlusTenTierN_WeakerThanTierNPlus2()
    {
        int compared = 0;
        foreach ((string slot, ItemArchetype[] gear, Func<ItemArchetype, float> stat) in Ladders())
        {
            for (int tier = 1; tier <= Table.TierCount; tier++)
            {
                ItemArchetype[] atTier = [.. gear.Where(g => Rules.GetItemTier(g.Id) == tier)];
                ItemArchetype[] twoUp = [.. gear.Where(g => Rules.GetItemTier(g.Id) == tier + 2)];
                if (atTier.Length == 0 || twoUp.Length == 0)
                {
                    continue;
                }

                float weakestTwoUp = twoUp.Min(stat);
                foreach (ItemArchetype item in atTier)
                {
                    float plusTen = stat(item) * ItemEnhancementPolicy.GetStatMultiplier(Rules, ItemEnhancementPolicy.MaxUpgradeLevel);
                    plusTen.Should().BeLessThan(weakestTwoUp, $"{slot}: +10 {item.Code} (tier {tier}) stays below every +0 tier {tier + 2} item");
                }

                compared++;
            }
        }

        compared.Should().BeGreaterThan(0);
    }

    [Fact]
    public void ForgeLadder_WithMaxEnchant_StillBelowTierNPlus2Plus10Percent()
    {
        int compared = 0;
        foreach ((string slot, ItemArchetype[] gear, Func<ItemArchetype, float> stat) in Ladders())
        {
            for (int tier = 1; tier <= Table.TierCount; tier++)
            {
                ItemArchetype[] atTier = [.. gear.Where(g => Rules.GetItemTier(g.Id) == tier)];
                ItemArchetype[] twoUp = [.. gear.Where(g => Rules.GetItemTier(g.Id) == tier + 2)];
                if (atTier.Length == 0 || twoUp.Length == 0)
                {
                    continue;
                }

                float bar = twoUp.Min(stat) * 1.10f;
                foreach (ItemArchetype item in atTier)
                {
                    // Every budget-legal line set (any rank, within the line cap and incompatibilities), the best one kept.
                    float enchant = MaxEnchantPower(item, tier, item.Category == ItemCategory.Weapon ? WeaponPower : ArmorPower);
                    float total = stat(item) * ItemEnhancementPolicy.GetStatMultiplier(Rules, ItemEnhancementPolicy.MaxUpgradeLevel) * enchant;
                    total.Should().BeLessThan(bar, $"{slot}: +10 {item.Code} (tier {tier}) with its best enchants (x{enchant:0.00}) stays below +0 tier {tier + 2} + 10%");
                }

                compared++;
            }
        }

        compared.Should().BeGreaterThan(0);
    }

    [Fact]
    public void ForgeCost_ScalesWithItemTier()
    {
        Table.TierCount.Should().Be(6, "one cost row per item tier 1..6");
        uint[] ingots = [.. s_ingots.Select(s_economy.Items.ResolveId)];
        for (int tier = 1; tier <= Table.TierCount; tier++)
        {
            EnhancementStep[] steps = Table.GetSteps(tier).ToArray();
            for (int level = 0; level < steps.Length; level++)
            {
                EnhancementStep step = steps[level];
                step.MaterialSpan.ToArray().Should().Contain(m => m.ItemId == ingots[tier - 1] && m.Quantity > 0, $"tier {tier} +{level} spends the tier's own ingot");
                if (tier > 1)
                {
                    EnhancementStep lower = Table.GetSteps(tier - 1)[level];
                    step.Gold.Should().BeGreaterThanOrEqualTo(lower.Gold * 2, $"tier {tier} +{level} costs at least twice tier {tier - 1}");
                    step.SuccessPermille.Should().Be(lower.SuccessPermille, "the odds do not depend on the tier");
                }
            }

            // The top levels (attempts toward +7..+10) also need the tier's rare catalyst; lower levels do not.
            int[] catalystLevels = [.. Enumerable.Range(0, steps.Length).Where(l => HasCatalyst(steps[l], tier))];
            catalystLevels.Should().Equal([6, 7, 8, 9], $"tier {tier} needs its catalyst exactly for +7..+10");
        }

        // An item resolves to its own tier's row: a tier-1 sword and a tier-4 cleaver pay very different prices.
        ItemSlot copper = Sword("copper_sword");
        ItemSlot cleaver = Sword("demon_cleaver");
        ItemEnhancementPolicy.TryGetStep(Rules, in copper, out EnhancementStep? cheap).Should().BeTrue();
        ItemEnhancementPolicy.TryGetStep(Rules, in cleaver, out EnhancementStep? dear).Should().BeTrue();
        dear!.Gold.Should().Be(cheap!.Gold * 320, "tier 4 multiplies the gold fee by 320");
    }

    [Fact]
    public void ForgeCost_HoursToPlusTen_MeetsGrindTargets()
    {
        int killsPerHour = s_economy.Config.DesignTargets.KillsPerHour;
        double[] hours = new double[Table.TierCount];
        for (int tier = 1; tier <= Table.TierCount; tier++)
        {
            double goldPerHour = GoldPerHour(s_tierLevel[tier - 1], killsPerHour);
            (double gold, string plan) = ExpectedGoldToPlusTen(tier);
            hours[tier - 1] = gold / goldPerHour;
            output.WriteLine($"tier {tier}: {gold:N0} gold expected (scrolls {plan}) at {goldPerHour:N0} g/h (level {s_tierLevel[tier - 1]}) = {hours[tier - 1]:0.0} h");
        }

        for (int tier = 1; tier <= Table.TierCount; tier++)
        {
            (double min, double max) = tier switch
            {
                <= 2 => (10.0, 20.0),
                <= 4 => (40.0, 80.0),
                _ => (120.0, double.MaxValue),
            };
            hours[tier - 1].Should().BeInRange(min, max, $"+0 -> +10 on a tier {tier} item is a {min}-{max} h grind");
        }
    }

    // Expected gold to take a fresh tier-N item from +0 to +10: every attempt pays the fee, the materials and the scroll
    // (all at base price); a destroyed item costs its replacement and starts over at +0. Each level picks whichever of
    // no scroll / ward / blessed scroll is cheapest in expectation (value iteration on the absorbing chain).
    private static (double Gold, string Plan) ExpectedGoldToPlusTen(int tier)
    {
        ReadOnlySpan<EnhancementStep> steps = Table.GetSteps(tier);
        int top = steps.Length;
        EnhancementProtection[] scrolls = Table.Protections.ToArray();
        double replacement = ReplacementPrice(tier);
        double[] value = new double[top + 1];
        int[] choice = new int[top];
        for (int iteration = 0; iteration < 20_000; iteration++)
        {
            double change = 0;
            for (int level = top - 1; level >= 0; level--)
            {
                EnhancementStep step = steps[level];
                double baseCost = step.Gold + step.MaterialSpan.ToArray().Sum(m => Price(m.ItemId) * m.Quantity);
                double best = Attempt(step, baseCost, null, value, level, replacement);
                int bestChoice = 0;
                for (int s = 0; s < scrolls.Length; s++)
                {
                    if (!scrolls[s].AppliesTo(step))
                    {
                        continue;
                    }

                    double withScroll = Attempt(step, baseCost + Price(scrolls[s].ItemId), scrolls[s], value, level, replacement);
                    if (withScroll < best)
                    {
                        best = withScroll;
                        bestChoice = s + 1;
                    }
                }

                change = Math.Max(change, Math.Abs(best - value[level]));
                value[level] = best;
                choice[level] = bestChoice;
            }

            if (change < 1e-6)
            {
                break;
            }
        }

        string plan = string.Join(' ', choice.Select(c => c == 0 ? "-" : c == 1 ? "W" : "B"));
        return (value[0], plan);
    }

    // One Bellman update for an attempt at `level`: the cost now, then the expected value of where the item lands.
    private static double Attempt(EnhancementStep step, double cost, EnhancementProtection? scroll, double[] value, int level, double replacement)
    {
        double p(EnhancementOutcome o) => Enumerable.Range(0, EnhancementTable.WeightTotal)
            .Count(roll => EnhancementTable.Resolve(step, roll, scroll) == o) / (double)EnhancementTable.WeightTotal;
        double success = p(EnhancementOutcome.Success);
        double stay = p(EnhancementOutcome.NoChange);
        double down = p(EnhancementOutcome.Downgrade);
        double destroyed = p(EnhancementOutcome.Destroyed);
        double rest = (success * value[level + 1]) + (down * value[Math.Max(0, level - 1)]) + (destroyed * (value[0] + replacement));
        return (cost + rest) / (1.0 - stay);
    }

    private static bool HasCatalyst(EnhancementStep step, int tier)
    {
        uint id = s_economy.Items.ResolveId(s_catalysts[tier - 1]);
        return step.MaterialSpan.ToArray().Any(m => m.ItemId == id);
    }

    private static double Price(uint itemId) => s_economy.Items.TryGet(itemId, out ItemCatalogEntry? e) ? e.BasePrice : 0.0;

    // The dearest enhanceable item of the tier (or the nearest lower tier that has one) is what a destroy costs.
    private static double ReplacementPrice(int tier)
    {
        for (int t = tier; t >= 1; t--)
        {
            double[] prices = [.. Rules.Items.All.ToArray()
                .Where(a => ItemEnhancementPolicy.IsEnhanceable(Rules, a.Id) && Rules.GetItemTier(a.Id) == t)
                .Select(a => Price(a.Id))];
            if (prices.Length > 0)
            {
                return prices.Max();
            }
        }

        return 0.0;
    }

    // Gold income at `level`: expected gold per normal kill averaged over the monster tables covering it (as #16).
    private static double GoldPerHour(int level, int killsPerHour)
    {
        double[] perKill = [.. s_economy.Loot.All.ToArray()
            .Where(t => t.Kind == LootSourceKind.Monster && !t.IsElite && !t.IsBoss && t.MinLevel <= level && level <= t.MaxLevel && t.GetGoldMean(level) > 0)
            .Select(t => t.ExpectedGoldPerKill(new LootContext(level, level)))];
        perKill.Should().NotBeEmpty($"some monsters drop gold at level {level}");
        return perKill.Average() * killsPerHour;
    }

    private static IEnumerable<(string Slot, ItemArchetype[] Gear, Func<ItemArchetype, float> Stat)> Ladders()
    {
        ItemArchetype[] all = [.. Rules.Items.All.ToArray().Where(a => ItemEnhancementPolicy.IsEnhanceable(Rules, a.Id))];
        yield return ("weapon", [.. all.Where(a => a.Category == ItemCategory.Weapon)], a => a.BaseDamage);
        foreach (EquipmentSlotKind slot in new[] { EquipmentSlotKind.Head, EquipmentSlotKind.Chest, EquipmentSlotKind.Legs, EquipmentSlotKind.Feet })
        {
            yield return (slot.ToString(), [.. all.Where(a => a.Category == ItemCategory.Armor && a.EquipSlot == slot)], a => a.ArmorDefense);
        }
    }

    private static float MaxEnchantPower(ItemArchetype item, int tier, Func<ItemEnchantments, float> power)
    {
        EnchantDefinition[] fits = [.. Enchants.All.ToArray().Where(d => EnchantmentCatalog.FitsItem(d, item, tier))];
        float best = 1f;
        void Walk(int start, ItemEnchantments lines)
        {
            best = MathF.Max(best, power(lines));
            if (lines.Count >= Enchants.GetMaxLines(tier))
            {
                return;
            }

            for (int i = start; i < fits.Length; i++)
            {
                EnchantDefinition def = fits[i];
                if (!Enchants.CanAdd(def, in lines))
                {
                    continue;
                }

                float room = Enchants.GetBudget(def.Category) - Enchants.GetUsedBudget(in lines, def.Category);
                for (byte rank = 1; rank <= def.MaxRank && def.BudgetAt(rank) <= room + 1e-4f; rank++)
                {
                    _ = lines.TryAppend(new EnchantLine(def.Id, rank), out ItemEnchantments next);
                    Walk(i + 1, next);
                }
            }
        }

        Walk(0, default);
        return best;
    }

    // The weapon-damage share of a weapon's lines: flat damage and every conditional bane/executioner line counted as active.
    private static float WeaponPower(ItemEnchantments lines)
    {
        float Pct(EnchantEffect e) => Enchants.SumEffect(in lines, e) * 0.01f;
        float bane = MathF.Max(Pct(EnchantEffect.BeastBanePercent), MathF.Max(Pct(EnchantEffect.UndeadBanePercent), Pct(EnchantEffect.ElementalBanePercent)));
        return (1f + Pct(EnchantEffect.WeaponDamagePercent)) * (1f + bane + Pct(EnchantEffect.ExecuteDamagePercent));
    }

    private static float ArmorPower(ItemEnchantments lines) => 1f + (Enchants.SumEffect(in lines, EnchantEffect.ArmorPercent) * 0.01f);

    private static ItemSlot Sword(string code)
    {
        uint id = s_economy.Items.ResolveId(code);
        return new ItemSlot(id, 1, InstanceId: 1UL, Durability: Rules.Items.TryGet(id, out ItemArchetype? def) ? def.MaxDurability : 0f);
    }
}
