// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Pairs;
using Carbon.Application.World.Players;
using Carbon.Contracts.Entities.Duels;
using Carbon.Primitives.Time;

namespace Carbon.Application.World.Duels;

/// <summary>
/// Asking for a duel and answering (ADR-084): the order of the refusals, the limit of invitations, and what an accepted
/// invitation starts. Call under the world lock.
/// </summary>
/// <param name="duels">The invitations and running duels.</param>
/// <param name="pair">Whether the two may duel.</param>
/// <param name="ring">Where an accepted duel is fought.</param>
/// <param name="hold">What the fighters had.</param>
/// <param name="ending">How an invitation ends.</param>
/// <param name="announcer">What the players are told.</param>
/// <param name="tickRate">World ticks per second.</param>
internal sealed class DuelRequests(
    DuelTable duels, DuelPairCheck pair, DuelRing ring, DuelHold hold, DuelEnding ending, DuelAnnouncer announcer, ushort tickRate)
{
    private readonly RequestLimit _limit = new(RequestLimit.PerWindow, SimulationTicks.Whole(RequestLimit.WindowSeconds, tickRate));

    /// <summary>Gets the number of characters whose challenges are still counted against the limit.</summary>
    public int ChallengerCount => _limit.Count;

    /// <summary>Invites <paramref name="other"/> to a duel.</summary>
    /// <returns>The refusal, or <see cref="DuelResult.None"/> when the invitation waits for an answer.</returns>
    public DuelResult Invite(PlayerState self, PlayerState? other, ulong now)
    {
        ulong connectionId = self.Session.ConnectionId;
        if (other is null || ReferenceEquals(other, self))
        {
            return announcer.Refusal(connectionId, DuelResult.NotFound, null);
        }

        ulong invited = other.Session.ConnectionId;
        DuelResult refusal = _limit.IsReached(self.Session.CharacterId, now) ? DuelResult.RateLimited : pair.Check(self, other, now);
        if (refusal == DuelResult.None && (duels.IsTaken(connectionId) || duels.IsTaken(invited)))
        {
            refusal = DuelResult.Busy;
        }

        if (refusal != DuelResult.None)
        {
            return announcer.Refusal(connectionId, refusal, other);
        }

        _limit.Record(self.Session.CharacterId, now);
        announcer.Both(duels.Invite(connectionId, invited, now));
        return DuelResult.None;
    }

    /// <summary>Accepts or declines an invitation: only the invited side can, naming the challenger.</summary>
    /// <returns>The refusal, or <see cref="DuelResult.None"/> when the answer was taken.</returns>
    public DuelResult Answer(PlayerState self, PlayerState? challenger, bool accept, ulong now)
    {
        ulong connectionId = self.Session.ConnectionId;
        if (challenger is null ||
            !duels.TryGet(connectionId, out ActiveDuel? duel) ||
            duel.Phase != DuelPhase.Invited ||
            duel.ConnectionOf(1) != connectionId ||
            duel.ConnectionOf(0) != challenger.Session.ConnectionId)
        {
            return announcer.Refusal(connectionId, DuelResult.NotFound, challenger);
        }

        if (!accept)
        {
            ending.Finish(duel, -1, DuelResult.Declined);
            return DuelResult.None;
        }

        DuelResult refusal = pair.Check(challenger, self, now);
        if (refusal != DuelResult.None)
        {
            ending.Finish(duel, -1, refusal);
            return refusal;
        }

        duel.Accept(ring.CenterBetween(challenger, self), now);
        hold.Take(duel, 0, challenger, self);
        hold.Take(duel, 1, self, challenger);
        announcer.Both(duel);
        return DuelResult.None;
    }

    /// <summary>Forgets, on every whole second, the limits that ran out. Allocation-free.</summary>
    public void Forget(ulong now)
    {
        if (_limit.Count > 0 && now % tickRate == 0UL)
        {
            _limit.Forget(now);
        }
    }
}
