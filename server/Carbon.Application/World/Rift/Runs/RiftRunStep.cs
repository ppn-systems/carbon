// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Players;
using Carbon.Application.World.Rift.Rewards;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Economy.Rift;

namespace Carbon.Application.World.Rift.Runs;

/// <summary>One tick of one started run, in its order. Call under the rift world's lock.</summary>
internal sealed class RiftRunStep(
    PlayerRegistry players,
    RiftDepartures departures,
    RiftMemberStep members,
    RiftWaves waves,
    RiftRewardService rewards,
    RiftExits exits,
    RiftReports reports)
{
    public void Step(RiftRun run, RiftTable table, WorldTicks ticks)
    {
        RiftRuns.ReadConnections(run, players);
        if (!departures.Step(run, table))
        {
            return;
        }

        // Ahead of the members: on the tick the boss falls, its blast and the floor already hurt nobody.
        switch (run.Advance(ticks.Now, members.AnyPresent(run)))
        {
            case RiftDue.OpenRoom:
                waves.Start(run, table);
                break;
            case RiftDue.Settle:
                rewards.CompleteRiftLocked(run, table, ticks.WholeSeconds(run.TicksLeft(ticks.Now)));
                break;
            case RiftDue.SendHome:
                exits.End(run, RiftEndReason.Completed);
                return;
            case RiftDue.Nothing:
            default:
                break;
        }

        members.Step(run, ticks.IsEvery(1));
        waves.DebugClear(run);
        reports.Push(run);
    }
}
