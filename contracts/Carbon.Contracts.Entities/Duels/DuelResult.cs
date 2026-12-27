// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Entities.Duels;

/// <summary>How a duel ended for the receiver, or why it was refused (ADR-084). Append only.</summary>
public enum DuelResult : byte
{
    /// <summary>No result.</summary>
    None = 0,

    /// <summary>The receiver won.</summary>
    Victory = 1,

    /// <summary>The receiver lost.</summary>
    Defeat = 2,

    /// <summary>Time ran out.</summary>
    Draw = 3,

    /// <summary>Called off with no winner (a monster hit, an admin command, a server shutdown).</summary>
    Cancelled = 4,

    /// <summary>The invitation was declined or withdrawn.</summary>
    Declined = 5,

    /// <summary>The invitation was not answered in time.</summary>
    Expired = 6,

    /// <summary>The players are too far apart.</summary>
    TooFar = 7,

    /// <summary>A player is trading, or already has an invitation or a duel.</summary>
    Busy = 8,

    /// <summary>A player is in combat.</summary>
    InCombat = 9,

    /// <summary>A player is dead.</summary>
    Dead = 10,

    /// <summary>Duels are not allowed in this world.</summary>
    NotHere = 11,

    /// <summary>One player blocked the other.</summary>
    Blocked = 12,

    /// <summary>Too many invitations in a short time.</summary>
    RateLimited = 13,

    /// <summary>No such player or invitation.</summary>
    NotFound = 14,
}
