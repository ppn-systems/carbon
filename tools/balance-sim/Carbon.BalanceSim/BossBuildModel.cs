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

    /// <summary>Gets the lowest stage at which <paramref name="lair"/> can appear in the world.</summary>
    public static int MinimumLairStage(BalanceContent content, BossLairConfig lair)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(lair);
        float nearest = LandBossLairSource.NearestLairDistance(lair);
        return (int)MathF.Floor(content.Scaling.EvaluateLevel(nearest, out _));
    }

    /// <summary>Flags builds that kill their boss under <see cref="MinKillSeconds"/>.</summary>
    public static void Check(IReadOnlyList<BuildRow> builds, List<Violation> violations)
    {
        ArgumentNullException.ThrowIfNull(builds);
        ArgumentNullException.ThrowIfNull(violations);
        foreach (BuildRow build in builds)
        {
            if (build.Power.BossTimeToKill < MinKillSeconds)
            {
                string survives = build.Power.BossTimeToDie > build.Power.BossTimeToKill ? "survives" : Invariant($"would die solo in {build.Power.BossTimeToDie:0} s");
                violations.Add(new Violation(Severity.Critical, "op-boss", build.Name, Invariant($"kills a stage {build.Level} {build.Power.Boss} in {build.Power.BossTimeToKill:0} s (floor {MinKillSeconds:0} s; {survives})")));
            }
        }
    }

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
