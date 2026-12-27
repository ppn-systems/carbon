// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Contracts.Items.Inventory;
using Carbon.Items.Definitions;

namespace Carbon.BalanceSim;

/// <summary>What becomes of the materials the run obtained.</summary>
internal static class MaterialUseModel
{
    /// <summary>One row per resource obtained, the least used first.</summary>
    public static IReadOnlyList<MaterialRow> Measure(BalanceContent content, SimulationResult run)
    {
        List<MaterialRow> rows = [];
        foreach (uint id in run.Stock.ObtainedItems)
        {
            if (content.Economy.Items.TryGet(id, out ItemCatalogEntry? item) && item.Category == ItemCategory.Resource)
            {
                rows.Add(new MaterialRow(item.Code, item.Tier, run.Stock.Obtained(id), run.Stock.Consumed(id), run.Stock.Sold(id), run.Stock.Count(id)));
            }
        }

        rows.Sort(static (a, b) => a.UsedShare.CompareTo(b.UsedShare));
        return rows;
    }

    /// <summary>Flags materials that pile up unused.</summary>
    public static void Check(IReadOnlyList<MaterialRow> materials, List<Violation> violations)
    {
        foreach (MaterialRow row in materials)
        {
            if (row.Obtained >= 100 && row.UsedShare < 0.05d)
            {
                violations.Add(new Violation(Severity.Warning, "dead-material", row.Code, Invariant($"{row.Obtained:N0} obtained, {row.UsedShare:P1} used by crafts, upgrades, repairs and consumables")));
            }
        }
    }

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
