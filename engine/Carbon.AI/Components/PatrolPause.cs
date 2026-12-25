// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.AI.Components;

/// <summary>
/// How long a patroller rests at a waypoint, part of its brain. The default is the brief stop of a monster on watch,
/// <see cref="BriefTicks"/> every time; a range draws each rest from the tick and the entity, never from the world seed.
/// </summary>
/// <param name="ShortestTicks">Shortest rest.</param>
/// <param name="LongestTicks">Longest rest; 0 for the brief stop.</param>
public readonly record struct PatrolPause(uint ShortestTicks, uint LongestTicks)
{
    /// <summary>The rest of a patroller that was given no range.</summary>
    public const uint BriefTicks = 20;
}
