// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Entities;

namespace Carbon.Application.World.Duels;

/// <summary>One duel of a pair, from invitation to end (ADR-084). Side 0 is the challenger. Only touched under the world lock.</summary>
internal sealed class ActiveDuel(uint id, ulong challenger, ulong invited, ulong startTick)
{
    private readonly ulong[] _connections = [challenger, invited];

    /// <summary>Gets the duel id (never 0).</summary>
    public uint Id { get; } = id;

    /// <summary>Gets or sets where the duel stands.</summary>
    public DuelPhase Phase { get; set; } = DuelPhase.Invited;

    /// <summary>Gets or sets the tick the current phase ends.</summary>
    public ulong PhaseEndTick { get; set; } = startTick;

    /// <summary>Gets or sets the centre of the ring.</summary>
    public Vector2 Center { get; set; }

    /// <summary>Gets the tick each side left the ring; 0 while inside.</summary>
    public ulong[] OutSinceTick { get; } = new ulong[2];

    /// <summary>Gets the sides' fighters; <see langword="null"/> until accepted.</summary>
    public DuelFighter?[] Fighters { get; } = new DuelFighter?[2];

    /// <summary>Gets the connection on <paramref name="side"/> (0 or 1).</summary>
    public ulong ConnectionOf(int side) => _connections[side];

    /// <summary>Gets the side of <paramref name="connectionId"/>, which must be one of the two.</summary>
    public int SideOf(ulong connectionId) => _connections[0] == connectionId ? 0 : 1;
}
