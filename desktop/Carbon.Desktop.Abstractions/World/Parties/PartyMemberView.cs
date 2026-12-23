// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Parties;

/// <summary>One member as the server last described it; <see cref="WorldId"/> is empty until its vitals arrive.</summary>
public sealed record PartyMemberView(
    string Name,
    bool Online,
    int Health = 0,
    int MaxHealth = 0,
    int Mana = 0,
    int MaxMana = 0,
    ulong Power = 0UL,
    int X = 0,
    int Y = 0,
    string WorldId = "",
    bool IsDead = false);
