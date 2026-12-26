// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Commands;

/// <summary>What the command executor asks about a player before a command runs.</summary>
internal interface ICommandGates
{
    /// <summary>Gets whether the connection's player is dead and waiting to respawn (ADR-031).</summary>
    bool IsPlayerDead(ulong connectionId);

    /// <summary>Gets whether the player's bag is frozen by an open player-to-player trade (ADR-059).</summary>
    bool IsBagFrozen(ulong connectionId);

    /// <summary>Gets whether nothing may leave the character for a place saved apart from it.</summary>
    bool IsBagLocked(ulong connectionId);

    /// <summary>Gets whether the player is in a duel's countdown or fight (ADR-084).</summary>
    bool IsDueling(ulong connectionId);
}
