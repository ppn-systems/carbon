// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Arenas;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Rift.Rewards;
using Carbon.Contracts.Adventures.Rifts;

namespace Carbon.Application.World.Rift.Runs;

/// <summary>How members leave a run and a run its zone. Call under the rift world's lock.</summary>
internal sealed class RiftExits(
    RiftRuns runs,
    RiftWaves waves,
    RiftReports reports,
    RiftBodies bodies,
    PlayerRegistry players,
    ArenaWayHome wayHome) : IRiftAbandon
{
    /// <summary>Takes a member out of the run; one who is here is told, made whole and sent home.</summary>
    public void Remove(RiftRun run, RiftMember member, RiftEndReason reason, RiftReward reward = default)
    {
        member.IsGone = true;
        member.GoneReason = reason;
        reports.Ended(run, member, reason, reward);
        if (member.ConnectionId != 0UL && players.TryGetByConnection(member.ConnectionId, out PlayerState? state))
        {
            bodies.Restore(state);
            _ = wayHome.SendOut(member.ConnectionId);
        }
    }

    /// <summary>Ends the run for everyone still in it.</summary>
    public void End(RiftRun run, RiftEndReason reason)
    {
        foreach (RiftMember member in run.Members)
        {
            if (!member.IsGone)
            {
                this.Remove(run, member, reason, member.Reward);
            }
        }

        this.Free(run);
    }

    public void Free(RiftRun run)
    {
        if (runs.Free(run))
        {
            waves.Clear(run.Zone);
        }
    }

    /// <summary>Moved out by another route (home recall, an admin move): the place is given up and the client told.</summary>
    public void AbandonRiftLocked(Guid characterId)
    {
        if (runs.FindMember(characterId, out RiftRun? run) is not { } member)
        {
            return;
        }

        member.IsGone = true;
        member.GoneReason = run!.Stage == RiftStage.Farewell ? RiftEndReason.Completed : RiftEndReason.Left;
        reports.Ended(run, member, member.GoneReason, member.Reward);
        if (run.ActiveCount == 0)
        {
            this.Free(run);
        }
    }
}
