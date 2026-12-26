// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Hosting;
using Carbon.Contracts.Maps;
using Carbon.Economy.WorldBoss;

namespace Carbon.Application.World.WorldBoss;

/// <summary>
/// The scheduled world boss (ADR-102): runs the turn of the Overworld, the only world that has one of these. The boss pays
/// only through its claims (<see cref="WorldBossClaimService"/>), never through the ordinary kill path. Call under the world
/// lock.
/// </summary>
internal sealed class WorldBossService(
    WorldTables tables,
    WorldBossFight fight,
    WorldBossSchedule schedule,
    WorldBossRaise raise,
    WorldBossHold hold,
    WorldBossEnd end,
    TimeProvider time)
{
    /// <summary>Gets whether the spot of the next turn is being looked for.</summary>
    public bool IsSearching => schedule.IsSearching;

    /// <summary>Every tick: holds the running boss, or takes a step of the search for the next spot.</summary>
    public void StepLocked()
    {
        if (tables.Economy?.WorldBoss is not { } table)
        {
            return;
        }

        if (fight.Phase != WorldBossPhase.Active)
        {
            schedule.StepSearchLocked(table.Settings);
        }
        else if (hold.HoldLocked(table.Settings) is { } outcome)
        {
            end.EndLocked(table, outcome);
        }
    }

    /// <summary>Once a second: moves the turn on.</summary>
    public void StepSecondLocked()
    {
        if (tables.Economy?.WorldBoss is not { } table)
        {
            return;
        }

        WorldBossDocument settings = table.Settings;
        long now = time.GetUtcNow().ToUnixTimeSeconds();
        switch (fight.Phase)
        {
            case WorldBossPhase.Announced:
                // A clock that jumped past the whole fight, or far back, drops the turn; it is never run twice.
                if (now >= fight.AppearUnix + settings.DurationSeconds || fight.AppearUnix - now > settings.PeriodSeconds)
                {
                    fight.Clear();
                }
                else if (now >= fight.AppearUnix)
                {
                    raise.RaiseLocked(table);
                }

                return;
            case WorldBossPhase.Active:
                if (fight.IsPhaseOver)
                {
                    end.EndLocked(table, WorldBossPhase.Escaped);
                }
                else
                {
                    hold.CountNearLocked(settings);
                }

                return;
            case WorldBossPhase.Defeated:
            case WorldBossPhase.Escaped:
                if (fight.IsPhaseOver)
                {
                    fight.Clear();
                }

                return;
            case WorldBossPhase.None:
            default:
                schedule.StepSecondLocked(table, now);
                return;
        }
    }
}
