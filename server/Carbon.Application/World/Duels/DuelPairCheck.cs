// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Players;
using Carbon.Application.World.PlayerTrade;
using Carbon.Contracts.Entities;

namespace Carbon.Application.World.Duels;

/// <summary>Whether two players may duel; asked at the invitation and again at the acceptance (ADR-084).</summary>
/// <param name="proximity">Reach and combat.</param>
/// <param name="allowed">Whether this world has duels at all.</param>
/// <param name="isTrading">Whether a connection is busy with a trade or a guild vault.</param>
/// <param name="blocks">Who blocks whom.</param>
internal sealed class DuelPairCheck(PairProximity proximity, bool allowed, Func<ulong, bool> isTrading, PlayerBlocks blocks)
{
    /// <summary>Everything a duel needs of the two, except that neither is in another one.</summary>
    /// <returns>The first reason against it, or <see cref="DuelResult.None"/>.</returns>
    public DuelResult Check(PlayerState a, PlayerState b, ulong now)
    {
        if (!allowed)
        {
            return DuelResult.NotHere;
        }

        if (a.IsDead || b.IsDead || !proximity.ArePlaced(a, b))
        {
            return DuelResult.Dead;
        }

        // Nobody is there to answer (ADR-124 D7).
        if (a.IsLingering || b.IsLingering)
        {
            return DuelResult.Busy;
        }

        if (proximity.IsInCombat(a, b, now))
        {
            return DuelResult.InCombat;
        }

        // Creative and god mode fill health every tick, so such a fight could not be lost.
        if (a.IsCreative || a.IsGodMode || b.IsCreative || b.IsGodMode)
        {
            return DuelResult.Busy;
        }

        // ADR-097: a player in a guild war takes no duel.
        if (a.Bout is not null and not DuelFighter || b.Bout is not null and not DuelFighter ||
            isTrading(a.Session.ConnectionId) || isTrading(b.Session.ConnectionId))
        {
            return DuelResult.Busy;
        }

        if (blocks.IsBetween(a, b))
        {
            return DuelResult.Blocked;
        }

        return proximity.IsOutOfReach(a, b) ? DuelResult.TooFar : DuelResult.None;
    }
}
