// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.Tower;

/// <summary>What a climber is told of a run. Call under the tower world's lock.</summary>
internal sealed class TowerReports(OutboundTickBuffer outbound, WorldTicks ticks)
{
    /// <summary>Sends the run's state when the seconds or the monsters left changed.</summary>
    public void Push(TowerRun run, int floorSeconds, int breakSeconds)
    {
        if (run.ConnectionId == 0UL)
        {
            run.SentSecondsLeft = -1;
            return;
        }

        int seconds = (int)ticks.SecondsUntil(run.DeadlineTick);
        if (seconds == run.SentSecondsLeft && run.MonstersLeft == run.SentMonstersLeft)
        {
            return;
        }

        run.SentSecondsLeft = seconds;
        run.SentMonstersLeft = run.MonstersLeft;
        outbound.Pending.TowerStatuses.Add((run.ConnectionId, new TowerStatusSnapshot(
            OpStatus.Ok,
            TowerError.None,
            IsReply: false,
            run.Phase,
            TowerEndReason.None,
            (ushort)run.Floor,
            (byte)Math.Min(run.MonstersLeft, byte.MaxValue),
            (ushort)Math.Min(seconds, ushort.MaxValue),
            (ushort)Math.Min(run.Phase == TowerPhase.Break ? breakSeconds : floorSeconds, ushort.MaxValue))));
    }

    public void Ended(TowerRun run, TowerEndReason reason) =>
        outbound.Pending.TowerStatuses.Add((run.ConnectionId, new TowerStatusSnapshot(
            OpStatus.Ok, TowerError.None, IsReply: false, TowerPhase.Ended, reason, (ushort)run.Floor, 0, 0)));
}
