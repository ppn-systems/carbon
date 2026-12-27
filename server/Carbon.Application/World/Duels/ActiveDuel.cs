// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Duels;
using Carbon.Primitives.Time;

namespace Carbon.Application.World.Duels;

/// <summary>
/// One duel of a pair, from invitation to end (ADR-084): its phase, the time left in it and each side's time outside the
/// ring. Side 0 is the challenger. Only touched under the world lock.
/// </summary>
internal sealed class ActiveDuel(uint id, ulong challenger, ulong invited, ulong now, ushort tickRate)
{
    /// <summary>Share of the damage a strike would do that a duel strike does (ADR-090). The only place to tune it.</summary>
    public const float DamageFactor = 0.17f;

    /// <summary>Radius of the ring in tiles.</summary>
    public const float RingTiles = 12f;

    /// <summary>Seconds an invitation waits.</summary>
    public const int InviteSeconds = Carbon.Contracts.Social.Notices.OfferLifetimes.DuelSeconds;

    /// <summary>Seconds of countdown.</summary>
    public const int CountdownSeconds = Carbon.Contracts.Entities.Duels.DuelTimings.CountdownSeconds;

    /// <summary>Longest fight in seconds; then it is a draw.</summary>
    public const int FightSeconds = 180;

    /// <summary>Seconds outside the ring that lose the duel.</summary>
    public const int ReturnSeconds = 5;

    private readonly ulong[] _connections = [challenger, invited];
    private readonly ulong[] _outSince = new ulong[2];

    /// <summary>Gets the duel id (never 0).</summary>
    public uint Id { get; } = id;

    /// <summary>Gets where the duel stands.</summary>
    public DuelPhase Phase { get; private set; } = DuelPhase.Invited;

    /// <summary>Gets the tick the current phase ends.</summary>
    public ulong PhaseEndTick { get; private set; } = now + SimulationTicks.Whole(InviteSeconds, tickRate);

    /// <summary>Gets the centre of the ring.</summary>
    public Vector2 Center { get; private set; }

    /// <summary>Gets the sides' fighters; <see langword="null"/> until accepted.</summary>
    public DuelFighter?[] Fighters { get; } = new DuelFighter?[2];

    /// <summary>Gets the connection on <paramref name="side"/> (0 or 1).</summary>
    public ulong ConnectionOf(int side) => _connections[side];

    /// <summary>Gets the side of <paramref name="connectionId"/>, which must be one of the two.</summary>
    public int SideOf(ulong connectionId) => _connections[0] == connectionId ? 0 : 1;

    /// <summary>The invitation was accepted: the countdown starts, in a ring around <paramref name="center"/>.</summary>
    public void Accept(Vector2 center, ulong tick)
    {
        this.Center = center;
        this.Phase = DuelPhase.Countdown;
        this.PhaseEndTick = tick + SimulationTicks.Whole(CountdownSeconds, tickRate);
    }

    /// <summary>The countdown ran out: the fight starts.</summary>
    public void StartFight(ulong tick)
    {
        this.Phase = DuelPhase.Fighting;
        this.PhaseEndTick = tick + SimulationTicks.Whole(FightSeconds, tickRate);
    }

    /// <summary>Ends the duel.</summary>
    /// <returns><see langword="false"/> when it had ended.</returns>
    public bool TryEnd()
    {
        if (this.Phase == DuelPhase.Ended)
        {
            return false;
        }

        this.Phase = DuelPhase.Ended;
        return true;
    }

    /// <summary>Records that <paramref name="side"/> is inside or outside the ring.</summary>
    /// <returns><see langword="true"/> when it left or came back.</returns>
    public bool TryCross(int side, bool outside, ulong tick)
    {
        if (outside == (_outSince[side] != 0UL))
        {
            return false;
        }

        _outSince[side] = outside ? tick : 0UL;
        return true;
    }

    /// <summary>Gets whether <paramref name="side"/> has been outside the ring long enough to lose.</summary>
    public bool HasStayedOut(int side, ulong tick) => _outSince[side] != 0UL && tick - _outSince[side] >= SimulationTicks.Whole(ReturnSeconds, tickRate);

    /// <summary>Gets the ticks left in the current phase; 0 once it ended.</summary>
    public ulong TicksLeft(ulong tick) => this.Phase == DuelPhase.Ended || this.PhaseEndTick <= tick ? 0UL : this.PhaseEndTick - tick;

    /// <summary>Gets the ticks <paramref name="side"/> has to come back; 0 while inside or once it ended.</summary>
    public ulong ReturnTicksLeft(int side, ulong tick) =>
        _outSince[side] == 0UL || this.Phase == DuelPhase.Ended
            ? 0UL
            : Math.Max(1UL, _outSince[side] + SimulationTicks.Whole(ReturnSeconds, tickRate) - tick);
}
