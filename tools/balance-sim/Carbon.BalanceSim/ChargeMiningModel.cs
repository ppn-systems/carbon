// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using Carbon.Economy;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Maps.Data;
using Carbon.Maps.Props;

namespace Carbon.BalanceSim;

/// <summary>
/// Mining with charges (ADR-228): the one kind of vein and the one charge that pay best. A charge brings no vein into the
/// world, it only spares the swinging, so a miner finishes <see cref="Gain"/> times the veins of the profile's rate, as
/// many to a charge as twice its reach in tiles. The ore is sold raw and the charges are paid for at list price.
/// </summary>
internal static class ChargeMiningModel
{
    /// <summary>Veins an hour with charges, as a multiple of veins an hour with a pick.</summary>
    public const double Gain = 2d;

    public static IReadOnlyList<IncomeSourceRow> Measure(BalanceContent content, BalanceProfile profile, SimulationResult run)
    {
        GameEconomy economy = content.Economy;
        List<(ItemChargeConfig Charge, string Code, double Cost)> charges = [];
        foreach (CraftingRecipe recipe in economy.Recipes.All)
        {
            ItemSlot made = recipe.Output;
            if (made.Quantity > 0 && economy.Items.TryGet(made.ItemId, out ItemCatalogEntry? entry) && entry.Charge is { } charge)
            {
                double ingredients = recipe.Ingredients.ToArray().Sum(i => (double)economy.Prices.GetListPrice(i.ItemId) * i.Quantity);
                charges.Add((charge, entry.Code, (economy.Prices.GetCraftingFee(recipe) + ingredients) / made.Quantity));
            }
        }

        List<IncomeSourceRow> rows = [];
        foreach ((int min, int max, _, double hunting) in IncomeSourceRow.Bands(run))
        {
            double best = 0d;
            string basis = "no charge and vein to pair";
            foreach (VeinRate vein in profile.Veins.Where(v => v.MinLevel <= min && !MapProp.IsTree(v.Prop)))
            {
                if (!content.Harvest.TryGet(vein.Prop, out PropHarvestRule rule))
                {
                    continue;
                }

                double worth = rule.Quantity * economy.Prices.GetMaxSellPrice(economy.Items.ResolveId(rule.ItemCode));
                byte tier = MapProp.BaselineDestructibility(vein.Prop).HarvestTier;
                foreach ((ItemChargeConfig charge, string code, double cost) in charges.Where(c => c.Charge.RockTier >= tier))
                {
                    double gold = vein.VeinsPerHour * Gain * (worth - (cost / (2f * charge.ReachTiles)));
                    if (gold > best)
                    {
                        (best, basis) = (gold, $"{code} on {vein.Prop}, {Gain:0} x the veins of a pick");
                    }
                }
            }

            rows.Add(new IncomeSourceRow("mining with charges", min, max, best, hunting, Repeatable: true, basis));
        }

        return rows;
    }
}
