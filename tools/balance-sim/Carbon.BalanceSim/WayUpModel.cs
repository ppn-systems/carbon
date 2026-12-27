// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Carbon.Economy.Config.Modeling;

namespace Carbon.BalanceSim;

/// <summary>
/// The way up against <c>designTargets.wayUp</c> (ADR-186), judged on the median over the runs of the judged keys: no
/// stage stalls, the named Power Realms are reached in their hours and the ore of a kit is soon gathered.
/// </summary>
internal static class WayUpModel
{
    /// <summary>
    /// One row per stage: the medians over the runs. The last row of a run is the stage it stopped on, which has no hours
    /// of its own, so it is neither judged nor a neighbour.
    /// </summary>
    /// <param name="runs">Runs of the same config under the judged keys.</param>
    /// <returns>The stages every run finished.</returns>
    public static IReadOnlyList<StageMedian> Stages(IReadOnlyList<SimulationResult> runs)
    {
        ArgumentNullException.ThrowIfNull(runs);
        int count = Math.Max(0, runs.Min(r => r.Levels.Count) - 1);
        List<StageMedian> stages = new(count);
        for (int i = 0; i < count; i++)
        {
            stages.Add(new StageMedian(
                runs[0].Levels[i].Level,
                Median(runs.Select(r => r.Levels[i].HoursInLevel)),
                Median(runs.Select(r => r.Levels[i].HoursInLevel <= 0d ? 0d : r.Levels[i].HoursAtVeins / r.Levels[i].HoursInLevel))));
        }

        return stages;
    }

    /// <summary>Flags the stages that take far longer than their neighbours or are mostly spent at veins.</summary>
    public static void CheckStages(WayUpTargets targets, IReadOnlyList<StageMedian> stages, List<Violation> violations)
    {
        for (int i = 0; i < stages.Count; i++)
        {
            StageMedian stage = stages[i];
            if (stage.Hours < targets.JudgedStageHours)
            {
                continue;
            }

            double neighbours = stages.Where((_, j) => Math.Abs(j - i) == 1).Select(s => s.Hours).DefaultIfEmpty(stage.Hours).Average();
            if (stage.Hours > targets.StageOverNeighbours * neighbours)
            {
                violations.Add(new Violation(Severity.Critical, "pacing", Invariant($"stage {stage.Level}"), Invariant($"{stage.Hours:0.00} h against {neighbours:0.00} h for its neighbours (over {targets.StageOverNeighbours:0.##} times)")));
            }

            if (stage.VeinShare > targets.VeinShare)
            {
                violations.Add(new Violation(Severity.Critical, "pacing", Invariant($"stage {stage.Level}"), Invariant($"{stage.VeinShare:P0} of {stage.Hours:0.00} h at veins (at most {targets.VeinShare:P0})")));
            }
        }
    }

    /// <summary>Flags the named Power Realms reached too early or too late.</summary>
    public static void CheckRealms(WayUpTargets targets, IReadOnlyList<IReadOnlyList<PowerRealmRow>> runs, List<Violation> violations)
    {
        foreach ((int tier, double hours) in targets.RealmHours.OrderBy(p => p.Key))
        {
            PowerRealmRow[] rows = [.. runs.Select(r => r.FirstOrDefault(x => x.Tier == tier)).OfType<PowerRealmRow>()];
            if (rows.Length == 0)
            {
                violations.Add(new Violation(Severity.Critical, "realm-hours", Invariant($"realm {tier}"), "no such Power Realm"));
                continue;
            }

            double reached = Median(rows.Select(r => r.HoursAtReach));
            if (Math.Abs(reached - hours) > targets.RealmHoursTolerance * hours)
            {
                violations.Add(new Violation(Severity.Critical, "realm-hours", rows[0].Code, Invariant($"reached at {reached:0} h, target {hours:0} h within {targets.RealmHoursTolerance:P0}")));
            }
        }
    }

    /// <summary>Flags the tiers whose kit takes too long at the ore veins.</summary>
    public static void CheckKits(WayUpTargets targets, IReadOnlyList<double> hoursByTier, List<Violation> violations)
    {
        for (int i = 0; i < hoursByTier.Count; i++)
        {
            if (hoursByTier[i] > targets.KitOreHours)
            {
                violations.Add(new Violation(Severity.Critical, "kit-ore", Invariant($"tier {i + 1}"), Invariant($"{hoursByTier[i]:0.0} h at its veins for the ore of one kit (at most {targets.KitOreHours:0.#})")));
            }
        }
    }

    /// <summary>Gets the median of the values.</summary>
    /// <param name="values">Values, at least one.</param>
    /// <returns>The median.</returns>
    public static double Median(IEnumerable<double> values)
    {
        double[] sorted = [.. values.Order()];
        int half = sorted.Length / 2;
        return sorted.Length % 2 == 1 ? sorted[half] : (sorted[half - 1] + sorted[half]) / 2d;
    }

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
