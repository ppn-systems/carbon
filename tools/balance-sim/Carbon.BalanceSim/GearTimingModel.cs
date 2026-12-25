// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace Carbon.BalanceSim;

/// <summary>Gear tiers come in order: none missed, skipped or completed before the tier below (ADR-080).</summary>
internal static class GearTimingModel
{
    /// <summary>Flags tiers the run missed, skipped or completed out of order.</summary>
    public static void Check(SimulationResult run, List<Violation> violations)
    {
        double previousHours = 0d;
        foreach (GearTierRow tier in run.GearTiers)
        {
            if (tier.RequiredLevel > run.Profile.TargetLevel)
            {
                continue;
            }

            if (tier.CompleteLevel == 0)
            {
                violations.Add(new Violation(Severity.Critical, "gear-missed", Invariant($"tier {tier.Tier}"), Invariant($"kit never completed before target stage {run.Profile.TargetLevel}")));
                continue;
            }

            if (tier.SkippedSlots > 0)
            {
                violations.Add(new Violation(Severity.Critical, "tier-skip", Invariant($"tier {tier.Tier}"), Invariant($"{tier.SkippedSlots} slot(s) went from a lower tier straight past tier {tier.Tier}")));
            }

            if (tier.Tier >= 2 && tier.CompleteHours < previousHours)
            {
                violations.Add(new Violation(Severity.Critical, "gear-order", Invariant($"tier {tier.Tier}"), Invariant($"completed at {tier.CompleteHours:0.0} h before tier {tier.Tier - 1} ({previousHours:0.0} h)")));
            }

            previousHours = tier.CompleteHours;
        }
    }

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
