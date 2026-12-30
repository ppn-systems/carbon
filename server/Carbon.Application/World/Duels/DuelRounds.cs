// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Contracts.Entities.Duels;

namespace Carbon.Application.World.Duels;

/// <summary>The clocks of the invitations and duels, and the ring of each fight.</summary>
internal sealed class DuelRounds(
    DuelTable duels,
    DuelRequests requests,
    DuelRing ring,
    DuelEnding ending,
    DuelAnnouncer announcer,
    IWorldClock clock)
{
    /// <summary>Runs the clocks and the ring. Call on the tick, under the world lock. Allocation-free.</summary>
    public void TickLocked()
    {
        ulong now = clock.CurrentTick;
        requests.Forget(now);

        for (int i = duels.Count - 1; i >= 0; i--)
        {
            this.Advance(duels[i], now);
        }
    }

    private void Advance(ActiveDuel duel, ulong now)
    {
        if (duel.Phase == DuelPhase.Invited)
        {
            if (now >= duel.PhaseEndTick)
            {
                ending.Finish(duel, -1, DuelResult.Expired);
            }

            return;
        }

        int loser = ring.Track(duel, now, out bool crossed);
        if (loser >= 0)
        {
            ending.Finish(duel, 1 - loser, DuelResult.None);
            return;
        }

        if (crossed)
        {
            announcer.Both(duel);
        }

        if (now >= duel.PhaseEndTick)
        {
            if (duel.Phase == DuelPhase.Fighting)
            {
                ending.Finish(duel, -1, DuelResult.Draw);
                return;
            }

            duel.StartFight(now);
            announcer.Both(duel);
        }
        else
        {
            announcer.EverySecond(duel, now);
        }
    }
}
