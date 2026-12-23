// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Creatures.Components;

/// <summary>
/// Server-only per-instance trait flags rolled at spawn on <see cref="MonsterComponent"/>.
/// </summary>
[Flags]
public enum MonsterTraits : byte
{
    /// <summary>No special per-instance traits.</summary>
    None = 0,

    /// <summary>This monster carries its species' rare status proc trait from <c>monsters.json</c>.</summary>
    RareProc = 1 << 0,

    /// <summary>Called up by another monster or by a command; it cannot be tamed (ADR-104).</summary>
    Summoned = 1 << 1,
}
