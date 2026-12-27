// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Spawning;

namespace Carbon.Desktop.Abstractions.World;

/// <summary>
/// The moments of an arrival (ADR-134) that picture, sound and HUD share. How long it lasts is the simulation's rule
/// (<see cref="MonsterArrival"/>); these say what happens when inside a boss's.
/// </summary>
public static class ArrivalBeats
{
    /// <summary>For this long the ground tells that a boss is coming before it does.</summary>
    public const float TellSeconds = 0.6f;

    /// <summary>A boss straightens up, with a thump.</summary>
    public const float ThumpSeconds = 1.4f;

    /// <summary>A boss roars, and its bar comes in.</summary>
    public const float RoarSeconds = 1.5f;

    /// <summary>After a boss's arrival the view takes this long to lean back.</summary>
    public const float LeanOutSeconds = 0.5f;

    /// <summary>A picture whose arrival has ended early in the simulation finishes within this long.</summary>
    public const float CatchUpSeconds = 0.1f;

    /// <summary>Whether a monster of <paramref name="rank"/> that has been arriving for <paramref name="seconds"/> still is.</summary>
    public static bool IsArriving(MonsterRank rank, float seconds) => seconds < MonsterArrival.SecondsOf(rank);
}
