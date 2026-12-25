// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Creatures.Spawning;
using Carbon.Creatures.Spawning.Config;

namespace Carbon.BalanceSim;

/// <summary>Legal builds against bosses: none may kill a boss of its stage too fast once lairs exist at that stage.</summary>
internal static class BossBuildModel
{
    /// <summary>A legal build killing a same-stage boss faster than this is overpowered.</summary>
    public const double MinKillSeconds = 60d;

    /// <summary>Flags builds that kill their boss under <see cref="MinKillSeconds"/>.</summary>
    public static void Check(BalanceContent content, IReadOnlyList<BuildRow> builds, List<Violation> violations)
    {
        int lowestLairStage = LowestLairStage(content);
        foreach (BuildRow build in builds)
        {
            if (build.Level >= lowestLairStage && build.Power.BossTimeToKill < MinKillSeconds)
            {
                string survives = build.Power.BossTimeToDie > build.Power.BossTimeToKill ? "survives" : Invariant($"would die solo in {build.Power.BossTimeToDie:0} s");
                violations.Add(new Violation(Severity.Critical, "op-boss", build.Name, Invariant($"kills a stage {build.Level} {build.Power.Boss} in {build.Power.BossTimeToKill:0} s (floor {MinKillSeconds:0} s; {survives})")));
            }
        }
    }

    // The lowest stage a land boss lair can have.
    private static int LowestLairStage(BalanceContent content)
    {
        float nearest = float.MaxValue;
        foreach (BossLairConfig lair in content.Creatures.Spawning.LandBossLairs)
        {
            nearest = MathF.Min(nearest, LandBossLairSource.NearestLairDistance(lair));
        }

        return (int)MathF.Floor(content.Scaling.EvaluateLevel(nearest, out _));
    }

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
