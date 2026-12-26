// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Economy.Config.Modeling;
using Carbon.Progression.Config;

namespace Carbon.BalanceSim;

/// <summary>
/// The growth of the far stages, to three decimals, that meets the realm hours of the way up best: the one whose farthest
/// realm, over the medians of the judged runs, is nearest its target as a share of it.
/// </summary>
internal static class GrowthFit
{
    private const int Steps = 200;
    private const double Step = 0.001d;

    /// <summary>Finds the growth.</summary>
    /// <param name="targets">Targets of the way up.</param>
    /// <param name="progression">Progression rules.</param>
    /// <param name="pace">Hours above the run.</param>
    /// <param name="runs">Runs of the judged keys.</param>
    /// <returns>The growth per stage and the largest distance from a target it leaves.</returns>
    public static (double GrowthPerStage, double Distance) Best(WayUpTargets targets, ProgressionConfig progression, EndgamePace pace, IReadOnlyList<SimulationResult> runs)
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(progression);
        ArgumentNullException.ThrowIfNull(pace);
        ArgumentNullException.ThrowIfNull(runs);
        (double Growth, double Distance) best = (0d, double.PositiveInfinity);
        for (int step = 0; step <= Steps; step++)
        {
            double growth = step * Step;
            double distance = 0d;
            foreach ((int tier, double hours) in targets.RealmHours)
            {
                if (progression.PowerRealms.Tiers.FirstOrDefault(t => t.Tier == tier) is not { } realm)
                {
                    continue;
                }

                double reached = WayUpModel.Median(runs.Select(run => HoursTo(run, pace, realm, growth)));
                distance = Math.Max(distance, Math.Abs(reached - hours) / hours);
            }

            if (distance < best.Distance)
            {
                best = (growth, distance);
            }
        }

        return best;
    }

    // A realm the run reached does not move with the growth; above it the hours are counted as the realm table counts them.
    private static double HoursTo(SimulationResult run, EndgamePace pace, PowerRealmTierConfig realm, double growth) =>
        realm.Tier <= run.FinalRealmTier
            ? run.RealmReachHours[realm.Tier]
            : run.TotalHours + (pace.Hours(run.FinalPower, Math.Max(run.FinalPower, realm.MinPower), growth) * run.HoursPerHuntingHour);
}
