// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Entities.Duels;

/// <summary>Times of a duel that the server keeps and the client counts to (ADR-084). Nothing of it travels.</summary>
public static class DuelTimings
{
    /// <summary>Seconds between an accepted challenge and the start of the fight.</summary>
    public const int CountdownSeconds = 3;
}
