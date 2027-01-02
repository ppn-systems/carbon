// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Carbon.Economy.Treasure;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Data;
using Carbon.Maps.Props;

namespace Carbon.BalanceSim;

/// <summary>
/// Great rocks (ADR-228 D3): a rock is a small surprise beside the ore, never better than the ore and never a supply of
/// gems. A monster is worth no more than the ore its band gives when none can come.
/// </summary>
internal static class GreatRockRewardModel
{
    /// <summary>The most rough gems an hour of mining may take from great rocks; reaching it is critical.</summary>
    public const double GemLimit = 1d;

    private const int OreRolls = 2;
    private const string GemCode = "rough_gem";

    public static IReadOnlyList<GreatRockRow> Measure(BalanceContent content, BalanceProfile profile)
    {
        if (content.Economy.Treasure is not { } treasure)
        {
            return [];
        }

        uint gem = content.Economy.Items.ResolveId(GemCode);
        List<GreatRockRow> rows = [];
        foreach (GreatRockBand band in treasure.GreatRocks.Bands)
        {
            double worth = 0d;
            double gems = 0d;
            foreach (GreatRockContent held in band.Contents)
            {
                GreatRockContent given = held.IsMonster ? band.Fallback : held;
                double share = (double)held.Weight / band.TotalWeight;
                worth += share * given.Quantity * content.Economy.Prices.GetMaxSellPrice(given.ItemId);
                gems += given.ItemId == gem ? share * given.Quantity : 0d;
            }

            double ore = MineCatalog.Shipped.Rows.Min(mine => OreWorth(content, mine.OresAt(band.MinTier)));
            rows.Add(new GreatRockRow(band.MinTier, worth, OreRolls * ore, profile.GreatRocksPerHour, profile.GreatRocksPerHour * gems));
        }

        return rows;
    }

    public static void Check(IReadOnlyList<GreatRockRow> rows, List<Violation> violations)
    {
        foreach (GreatRockRow row in rows)
        {
            string subject = string.Create(CultureInfo.InvariantCulture, $"tier {row.MinTier}");
            if (row.TableWorth >= row.TwoOreRolls)
            {
                violations.Add(new Violation(Severity.Critical, "great-rock-worth", subject, string.Create(CultureInfo.InvariantCulture, $"a rock is worth {row.TableWorth:0.0}, not under the {row.TwoOreRolls:0.0} of two ore veins")));
            }

            if (row.GemsPerHour >= GemLimit)
            {
                violations.Add(new Violation(Severity.Critical, "great-rock-gems", subject, string.Create(CultureInfo.InvariantCulture, $"{row.GemsPerHour:0.00} rough gems an hour of mining from {row.RocksPerHour:0} rocks")));
            }
        }
    }

    // The mean sale value of one ore vein of a table; stone is not ore.
    private static double OreWorth(BalanceContent content, MineOreTable table)
    {
        double worth = 0d;
        double shares = 0d;
        for (int i = 0; i < table.Ores.Length; i++)
        {
            MapPropKind ore = table.Ores[i];
            if (ore is MapPropKind.Boulder or MapPropKind.BasaltPillar or MapPropKind.GreatRock ||
                !content.Harvest.TryGet(ore, out PropHarvestRule rule))
            {
                continue;
            }

            worth += table.Shares[i] * rule.Quantity * content.Economy.Prices.GetMaxSellPrice(content.Economy.Items.ResolveId(rule.ItemCode));
            shares += table.Shares[i];
        }

        return shares <= 0d ? 0d : worth / shares;
    }
}
