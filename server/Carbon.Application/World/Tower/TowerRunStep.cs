// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core.Time;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Economy.Tower;
using Carbon.Items.Tower;

namespace Carbon.Application.World.Tower;

/// <summary>One tick of one run: its timers, its floor and its end. Call under the tower world's lock.</summary>
internal sealed class TowerRunStep(TowerRunEnds ends, TowerWaves waves, TowerReports reports, TowerFloorClears clears, WorldTicks ticks)
{
    public void Step(TowerRun run, TowerTable table)
    {
        bool present = run.ConnectionId != 0UL;
        if (present)
        {
            run.AbsentSinceTick = 0UL;
        }
        else if (run.AbsentSinceTick == 0UL)
        {
            run.AbsentSinceTick = ticks.Now;
        }

        if (run.PendingEnd != TowerEndReason.None)
        {
            ends.End(run, run.PendingEnd);
            return;
        }

        if (run.IsFarewell)
        {
            if (ticks.Now >= run.DeadlineTick)
            {
                ends.End(run, TowerEndReason.Completed);
                return;
            }
        }
        else if (!present && ticks.Now - run.AbsentSinceTick > ticks.Of(table.ReconnectSeconds))
        {
            ends.End(run, TowerEndReason.Disconnected);
            return;
        }
        else if (run.Phase == TowerPhase.Fighting)
        {
            if (run.MonstersLeft == 0 && present)
            {
                clears.Record(run);
                run.Phase = TowerPhase.Break;
                run.DeadlineTick = ticks.Now + ticks.Of(run.IsFarewell ? TowerRules.FarewellSeconds : table.BreakSeconds);
            }
            else if (ticks.Now >= run.DeadlineTick)
            {
                ends.End(run, TowerEndReason.TimedOut);
                return;
            }
        }
        else if (ticks.Now >= run.DeadlineTick && present)
        {
            waves.Start(run, table, run.Floor + 1);
        }

        reports.Push(run);
    }
}
