// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Entities.Duels;

/// <summary>Where a duel stands (ADR-084).</summary>
public enum DuelPhase : byte
{
    /// <summary>No duel.</summary>
    None = 0,

    /// <summary>An invitation waits for an answer.</summary>
    Invited = 1,

    /// <summary>Accepted; the fight has not started.</summary>
    Countdown = 2,

    /// <summary>The fighters can hurt each other.</summary>
    Fighting = 3,

    /// <summary>Over, or refused; <see cref="DuelResult"/> says why.</summary>
    Ended = 4,
}
