// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Creatures.Spawning;

/// <summary>Unreplaced kills of a player who left the world or the ground, kept for whoever stands there next.</summary>
internal struct DepartedDebt
{
    /// <summary>Where the first of the kills happened.</summary>
    public Vector2 Ground;

    /// <summary>Kills not replaced when the player left.</summary>
    public int Debt;

    /// <summary>Replacements the player could still make.</summary>
    public float Tokens;

    /// <summary>The tick the debt was left.</summary>
    public ulong Tick;
}
