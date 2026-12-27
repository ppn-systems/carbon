// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Entities.Duels;

/// <summary>What a <c>DuelCommand</c> asks for (ADR-084 D9).</summary>
public enum DuelAction : byte
{
    /// <summary>Challenge the target player.</summary>
    Invite = 1,

    /// <summary>Accept the waiting invitation of the target player.</summary>
    Accept = 2,

    /// <summary>Decline the waiting invitation of the target player.</summary>
    Decline = 3,

    /// <summary>Give up the running duel, or withdraw an invitation.</summary>
    Forfeit = 4,
}
