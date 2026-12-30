// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Grounds;
using Carbon.Contracts.Adventures.Defence;
using Carbon.Maps.Building.Defence;

namespace Carbon.Application.World.Defence;

/// <summary>
/// Whether a plot is free for a raid (ADR-096 D5): not under one, not resting from one, and the world not full of them.
/// Call under the world lock.
/// </summary>
internal sealed class PlotClaims(DefenceGrounds grounds, RaidMarks marks, DefenceRules rules)
{
    /// <summary>Gets why the plot of the post cannot be raided now, with the seconds it rests; null when it can.</summary>
    public DefencePhase? Judge(int postX, int postY, ulong ownerId, out ushort seconds)
    {
        seconds = 0;
        foreach (DefenceBattle running in grounds.Battles)
        {
            if (grounds.AreLinked(running.OwnerId, ownerId) && DefencePlots.Overlap(rules, postX, postY, running.PostX, running.PostY))
            {
                return DefencePhase.Busy;
            }
        }

        if (marks.IsResting(postX, postY, ownerId, out seconds))
        {
            return DefencePhase.Cooldown;
        }

        return grounds.Battles.Count >= rules.MaxBattles ? DefencePhase.WorldFull : null;
    }
}
