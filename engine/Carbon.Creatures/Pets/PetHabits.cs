// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Creatures.Pets;

/// <summary>
/// How a pet behaves around its owner, in the values that are part of play and not of <c>pets.json</c> (ADR-104): pixels,
/// tiles and seconds.
/// </summary>
public static class PetHabits
{
    /// <summary>How near a pet must be to bite, in pixels.</summary>
    public const float BiteReachPixels = 40f;

    /// <summary>How much nearer than its bite a pet closes in on a target, in pixels.</summary>
    public const float BiteClosingPixels = 10f;

    /// <summary>How near its heel a pet rests, in pixels.</summary>
    public const float HeelSlackPixels = 10f;

    /// <summary>How far behind a pet may fall before it is brought to its owner, in pixels.</summary>
    public const float TeleportPixels = 320f;

    /// <summary>The fastest a pet moves, in pixels per second.</summary>
    public const float MaxSpeed = 260f;

    /// <summary>
    /// The top speed of a pet running ahead, pixels per second: twice a walk, or it could not pass its walking owner
    /// within the run.
    /// </summary>
    public const float DashMaxSpeed = 360f;

    /// <summary>The speed for each pixel still to go, so that a pet slows as it arrives.</summary>
    public const float SpeedPerPixel = 5f;

    /// <summary>How long a pet remembers whom its owner fought, in seconds.</summary>
    public const uint TargetMemorySeconds = 6U;

    /// <summary>How far a fetching pet picks up its owner's drops, in tiles.</summary>
    public const float FetchTiles = 4f;

    /// <summary>How far a warning pet notices monsters, in tiles.</summary>
    public const float WarnTiles = 10f;

    /// <summary>How far a prospecting pet looks for ore, in tiles.</summary>
    public const int ProspectTiles = 10;

    /// <summary>The seconds between two looks for ore.</summary>
    public const uint ProspectSeconds = 3U;

    /// <summary>The seconds between two distractions.</summary>
    public const uint DistractionCooldownSeconds = 15U;

    /// <summary>The seconds a distraction holds a monster.</summary>
    public const uint DistractionSeconds = 2U;

    /// <summary>The farthest a pet runs ahead of its walking owner, in pixels.</summary>
    public const float DashPixels = 64f;

    /// <summary>The shortest run ahead, in pixels.</summary>
    public const float DashShortestPixels = 44f;

    /// <summary>How long a run ahead lasts, in seconds.</summary>
    public const float DashSeconds = 1.5f;

    /// <summary>How long the owner walks before the pet may run ahead, in seconds.</summary>
    public const float DashAfterWalkSeconds = 2f;

    /// <summary>The seconds in which a pet runs ahead at most once.</summary>
    public const float DashSlotSeconds = 6f;

    /// <summary>Gets where a pet waits, from its owner.</summary>
    public static Vector2 Heel => new(-26f, 14f);
}
