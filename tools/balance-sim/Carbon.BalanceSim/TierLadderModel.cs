// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Items.Enhancement;

namespace Carbon.BalanceSim;

/// <summary>The tier ladder: tier N at +10 with its best enchants must stay below a +0 tier N+2 hero.</summary>
internal static class TierLadderModel
{
    /// <summary>One row per tier that has two tiers above it.</summary>
    public static IReadOnlyList<LadderRow> Measure(BuildSearch search, GearLadder ladder)
    {
        // At the reference stage of tier N+2: tier N maxed (+10, best enchants) against tier N+1 and N+2 at +0.
        List<LadderRow> rows = [];
        for (int tier = 1; tier + 2 <= ladder.TierCount; tier++)
        {
            int level = ladder.RequiredLevel[tier + 2];
            CharacterLoadout maxed = search.Dress(tier, level, ItemEnhancementPolicy.MaxUpgradeLevel, enchant: true);
            Power maxedPower = search.Assess(maxed);
            Power next = search.Assess(search.Dress(tier + 1, level, 0, enchant: false));
            Power twoUp = search.Assess(search.Dress(tier + 2, level, 0, enchant: false));
            rows.Add(new LadderRow(tier, level, maxedPower, next, twoUp));
        }

        return rows;
    }

    /// <summary>Flags a maxed tier that is as strong as the tier two above it.</summary>
    public static void Check(IReadOnlyList<LadderRow> rows, List<Violation> violations)
    {
        foreach (LadderRow row in rows)
        {
            if (row.Maxed.Index >= row.TwoUp.Index)
            {
                violations.Add(new Violation(Severity.Critical, "op-ladder", Invariant($"tier {row.Tier} +10 enchanted"), Invariant($"power {row.Maxed.Index:0.000} ≥ a +0 tier {row.Tier + 2} player ({row.TwoUp.Index:0.000}) at stage {row.Level}")));
            }
        }
    }

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
