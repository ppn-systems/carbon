// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Carbon.Economy;
using Carbon.Economy.Loot;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Items.Enhancement;
using Carbon.Progression.Characters;

namespace Carbon.BalanceSim;

/// <summary>
/// The boss signature items (prompt 127): the kills one solo player needs for each, by the boss's direct drop or by
/// crafting it from trophies, and its strength against the best crafted piece of its tier.
/// </summary>
internal static class SignatureItemModel
{
    /// <summary>Fewest expected kills wanted.</summary>
    public const double MinKills = 15d;

    /// <summary>Most expected kills wanted.</summary>
    public const double MaxKills = 35d;

    /// <summary>A signature item may be this much stronger than the best crafted piece.</summary>
    public const double MaxStrength = 1.05d;

    // The level whose loot entries count; boss tables have no entry that starts later than the trophy.
    private const int LootLevel = 50;

    private static readonly byte[] s_forge = [0, ItemEnhancementPolicy.MaxUpgradeLevel];

    /// <summary>One row per boss loot table with a signature piece.</summary>
    public static IReadOnlyList<SignatureRow> Measure(BalanceContent content, CombatModel combat, BuildSearch search, GearLadder ladder)
    {
        GameEconomy economy = content.Economy;
        List<SignatureRow> rows = [];
        foreach (LootTable table in economy.Loot.All)
        {
            if (table.SignatureItemId == 0U || !economy.Items.TryGet(table.SignatureItemId, out ItemCatalogEntry? item))
            {
                continue;
            }

            (double chance, int trophies) = TrophyRoute(economy, table, item.Id);
            double drop = table.SignatureChancePpm / 1_000_000d;
            int rolls = table.Rolls + table.BossExtraRolls;
            (ItemCatalogEntry? best, double strength) = Compare(economy, combat, search, ladder, item);
            rows.Add(new SignatureRow(
                table.Id,
                item.Code,
                item.Tier,
                1d / drop,
                ExpectedKills(0d, chance, rolls, trophies),
                ExpectedKills(drop, chance, rolls, trophies),
                best?.Code ?? string.Empty,
                strength));
        }

        return rows;
    }

    /// <summary>Flags an item stronger than the rule allows, and warns about one whose kills are off target.</summary>
    public static void Check(IReadOnlyList<SignatureRow> rows, List<Violation> violations)
    {
        foreach (SignatureRow row in rows)
        {
            if (row.Crafted.Length == 0 || row.Strength > MaxStrength + 1e-9)
            {
                violations.Add(new Violation(
                    Severity.Critical,
                    "signature-strength",
                    row.Item,
                    string.Create(CultureInfo.InvariantCulture, $"{row.Strength:0.000} times the best crafted piece '{row.Crafted}' (limit {MaxStrength:0.00})")));
            }

            if (row.Kills < MinKills || row.Kills > MaxKills)
            {
                violations.Add(new Violation(
                    Severity.Warning,
                    "signature-kills",
                    row.Item,
                    string.Create(CultureInfo.InvariantCulture, $"{row.Kills:0.0} expected kills (target {MinKills:0}-{MaxKills:0})")));
            }
        }
    }

    /// <summary>
    /// Expected kills until the direct drop (<paramref name="drop"/> per kill) or <paramref name="trophies"/> trophies, each
    /// of <paramref name="rolls"/> picks per kill giving one with <paramref name="chance"/>.
    /// </summary>
    public static double ExpectedKills(double drop, double chance, int rolls, int trophies)
    {
        if (trophies <= 0 || chance <= 0d || rolls <= 0)
        {
            return drop <= 0d ? double.PositiveInfinity : 1d / drop;
        }

        double[] gain = new double[rolls + 1];
        for (int j = 0; j <= rolls; j++)
        {
            double ways = 1d;
            for (int i = 0; i < j; i++)
            {
                ways = ways * (rolls - i) / (i + 1);
            }

            gain[j] = ways * Math.Pow(chance, j) * Math.Pow(1d - chance, rolls - j);
        }

        // e[held] = expected kills still needed; a kill that adds nothing and drops nothing returns to the same state.
        double[] e = new double[trophies];
        for (int held = trophies - 1; held >= 0; held--)
        {
            double sum = 1d;
            for (int j = 1; j <= rolls && held + j < trophies; j++)
            {
                sum += (1d - drop) * gain[j] * e[held + j];
            }

            e[held] = sum / (1d - ((1d - drop) * gain[0]));
        }

        return e[0];
    }

    private static (double Chance, int Quantity) TrophyRoute(GameEconomy economy, LootTable table, uint signature)
    {
        foreach (CraftingRecipe recipe in economy.Recipes.All)
        {
            if (recipe.Output.ItemId != signature)
            {
                continue;
            }

            foreach (RecipeIngredient ingredient in recipe.Ingredients)
            {
                int total = table.NothingWeight;
                int weight = 0;
                foreach (LootEntry entry in table.Weighted)
                {
                    if (!entry.AllowsLevel(LootLevel))
                    {
                        continue;
                    }

                    total += entry.Weight;
                    weight += entry.ItemId == ingredient.ItemId ? entry.Weight : 0;
                }

                if (weight > 0 && economy.Items.TryGet(ingredient.ItemId, out ItemCatalogEntry? trophy) && trophy.Tags.Contains("boss", StringComparer.Ordinal))
                {
                    return ((double)weight / total, ingredient.Quantity);
                }
            }
        }

        return (0d, 0);
    }

    // The best crafted piece of the same tier and kind: a weapon by damage per second in the same hands, an accessory by
    // the ladder's stat budget.
    private static (ItemCatalogEntry? Best, double Strength) Compare(
        GameEconomy economy, CombatModel combat, BuildSearch search, GearLadder ladder, ItemCatalogEntry item)
    {
        HashSet<uint> signatures = [];
        foreach (LootTable table in economy.Loot.All)
        {
            _ = signatures.Add(table.SignatureItemId);
        }

        ItemCatalogEntry? best = null;
        double bestRatio = 0d;
        foreach (CraftingRecipe recipe in economy.Recipes.All)
        {
            if (signatures.Contains(recipe.Output.ItemId) ||
                !economy.Items.TryGet(recipe.Output.ItemId, out ItemCatalogEntry? other) ||
                other.Category != item.Category || other.Tier != item.Tier || Reach(other) != Reach(item))
            {
                continue;
            }

            double ratio = item.Category == ItemCategory.Weapon
                ? DamageRatio(combat, search, ladder, item, other)
                : GearLadder.StatBudget(item) / Math.Max(1d, GearLadder.StatBudget(other));

            // The smallest ratio names the strongest crafted piece.
            if (best is null || ratio < bestRatio)
            {
                best = other;
                bestRatio = ratio;
            }
        }

        return (best, bestRatio);
    }

    private static ToolCapabilities Reach(ItemCatalogEntry item) =>
        item.Capabilities & (ToolCapabilities.MeleeWeapon | ToolCapabilities.RangedBow | ToolCapabilities.MagicFocus);

    // The worst case of forge +0 and the highest level, both weapons on the same character at the signature's level.
    private static double DamageRatio(CombatModel combat, BuildSearch search, GearLadder ladder, ItemCatalogEntry item, ItemCatalogEntry other)
    {
        double worst = 0d;
        foreach (byte forge in s_forge)
        {
            CharacterLoadout hero = search.Dress(Math.Min(item.Tier, ladder.TierCount), item.RequiredLevel, forge, enchant: false);
            worst = Math.Max(worst, Damage(combat, hero, item, forge) / Damage(combat, hero, other, forge));
        }

        return worst;
    }

    private static double Damage(CombatModel combat, CharacterLoadout hero, ItemCatalogEntry weapon, byte forge)
    {
        hero.Equipment.SetSlot(CharacterLoadout.WeaponSlot, new ItemSlot(weapon.Id, 1, 1UL, weapon.MaxDurability, forge));
        DerivedCharacterStats stats = combat.Stats(hero);
        return combat.DamagePerSecond(hero, in stats, 0f);
    }
}

/// <summary>One boss signature item.</summary>
/// <param name="Boss">Loot table of its boss.</param>
/// <param name="Item">Item code.</param>
/// <param name="Tier">Item tier.</param>
/// <param name="DropKills">Expected kills by the direct drop alone.</param>
/// <param name="CraftKills">Expected kills by trophies alone.</param>
/// <param name="Kills">Expected kills with both routes.</param>
/// <param name="Crafted">The best crafted piece it is compared with.</param>
/// <param name="Strength">Its strength over that piece.</param>
internal sealed record SignatureRow(string Boss, string Item, int Tier, double DropKills, double CraftKills, double Kills, string Crafted, double Strength);
