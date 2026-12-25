// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Players;
using Carbon.Contracts.Entities;

namespace Carbon.Application.World.Duels;

/// <summary>Every way a duel ends: both fighters get back what they had, both are told and the duel leaves the table.</summary>
/// <param name="duels">The invitations and running duels.</param>
/// <param name="hold">What the fighters had.</param>
/// <param name="announcer">What the players are told.</param>
/// <param name="onWon">Hears a duel's winner.</param>
internal sealed class DuelEnding(DuelTable duels, DuelHold hold, DuelAnnouncer announcer, Action<PlayerState> onWon)
{
    /// <summary>
    /// Ends <paramref name="duel"/>, unless it has ended. <paramref name="winner"/> is the winning side, or -1 when there
    /// is none and <paramref name="result"/> says why.
    /// </summary>
    public void Finish(ActiveDuel duel, int winner, DuelResult result)
    {
        if (!duel.TryEnd())
        {
            return;
        }

        for (int side = 0; side < 2; side++)
        {
            if (duel.Fighters[side] is { } fighter)
            {
                hold.GiveBack(fighter);
            }
        }

        for (int side = 0; side < 2; side++)
        {
            DuelResult mine = winner < 0 ? result : winner == side ? DuelResult.Victory : DuelResult.Defeat;
            announcer.Status(duel, side, mine);
            if (mine == DuelResult.Victory && duel.Fighters[side] is { } victor)
            {
                onWon(victor.State);
            }
        }

        duels.Remove(duel);
    }

    /// <summary>A side walks away, by command or by leaving the world: an invitation is declined, a fight is lost.</summary>
    public void Leave(ActiveDuel duel, ulong connectionId)
    {
        if (duel.Phase == DuelPhase.Invited)
        {
            this.Finish(duel, -1, DuelResult.Declined);
        }
        else
        {
            this.Finish(duel, 1 - duel.SideOf(connectionId), DuelResult.None);
        }
    }
}
