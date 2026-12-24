// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Creatures.Spawning;

/// <summary>What the spawner remembers about one player between scans.</summary>
internal struct PlayerSpawnState
{
    /// <summary>Kills not yet replaced, at most the budget (ADR-118 D3).</summary>
    public int Debt;

    /// <summary>Replacements that may be made now, at most the burst; refilled at the refill rate.</summary>
    public float Tokens;

    /// <summary>Where the first of those kills happened: walking a spawn radius away leaves the debt there.</summary>
    public Vector2 Ground;

    /// <summary>The budget of the last scan that shared one, or 0 before the first.</summary>
    public int Budget;

    /// <summary>Whether the player had more monsters than the world total left them at the last share.</summary>
    public bool IsOver;

    /// <summary>The last scan that saw the player.</summary>
    public ulong SeenScan;
}
