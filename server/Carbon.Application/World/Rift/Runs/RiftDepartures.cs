// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Parties;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Economy.Rift;

namespace Carbon.Application.World.Rift.Runs;

/// <summary>
/// Who drops out of a run on a tick, and whether the run goes on at all: leaving, a lost link, a disbanded party and the
/// clock (ADR-106 D7, ADR-189 D9). Call under the rift world's lock.
/// </summary>
internal sealed class RiftDepartures(RiftExits exits, PartyShare partyShare, WorldTicks ticks)
{
    /// <summary>Takes out whoever goes.</summary>
    /// <returns>Whether the run goes on.</returns>
    public bool Step(RiftRun run, RiftTable table)
    {
        bool won = run.Stage == RiftStage.Farewell;
        foreach (RiftMember member in run.Members)
        {
            if (member.IsGone)
            {
                continue;
            }

            if (member.ConnectionId != 0UL)
            {
                member.AbsentSinceTick = 0UL;
            }
            else if (member.AbsentSinceTick == 0UL)
            {
                member.AbsentSinceTick = ticks.Now;
                member.LastSent = default;
                member.LastHealth = -1f;
            }

            if (member.IsLeaving)
            {
                exits.Remove(run, member, won ? RiftEndReason.Completed : RiftEndReason.Left, member.Reward);
            }
            else if (!won && member.ConnectionId == 0UL && ticks.Now - member.AbsentSinceTick > ticks.Of(table.ReconnectSeconds))
            {
                exits.Remove(run, member, RiftEndReason.Disconnected);
            }
        }

        // A rift for one has no party to lose (ADR-189 D4).
        if (!won && !run.OutlivedParty && run.Group.TryGetParty(out long partyId) &&
            partyShare.Roster is { } roster && !roster.Exists(partyId))
        {
            if (!roster.TryGetLapse(partyId, out System.Guid lapsed) || !WasDisconnectedOut(run, lapsed))
            {
                exits.End(run, RiftEndReason.PartyDisbanded);
                return false;
            }

            run.OutlivedParty = true;
        }

        if (run.ActiveCount == 0)
        {
            exits.Free(run);
            return false;
        }

        if (run.IsTimedOut(ticks.Now))
        {
            exits.End(run, RiftEndReason.TimedOut);
            return false;
        }

        return true;
    }

    private static bool WasDisconnectedOut(RiftRun run, System.Guid characterId)
    {
        foreach (RiftMember member in run.Members)
        {
            if (member.CharacterId == characterId)
            {
                return member.GoneReason == RiftEndReason.Disconnected;
            }
        }

        return false;
    }
}
