// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Social.Parties;

/// <summary>One member's condition as the world sees it; values are whole so that an idle member compares equal.</summary>
public readonly record struct PartyVitalsSnapshot(
    int Health,
    int MaxHealth,
    int Mana,
    int MaxMana,
    ulong Power,
    int X,
    int Y,
    string WorldId,
    bool IsDead);
