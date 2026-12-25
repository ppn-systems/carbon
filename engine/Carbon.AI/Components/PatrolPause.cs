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

    /// <summary>Gets the length of the rest that <paramref name="entityId"/> takes from <paramref name="tickIndex"/> on.</summary>
    public uint TicksFor(ulong tickIndex, int entityId)
    {
        if (this.LongestTicks == 0U)
        {
            return BriefTicks;
        }

        // SplitMix64 over both, so neighbours that arrive on one tick do not set off together.
        ulong mixed = unchecked((tickIndex * 0x9E3779B97F4A7C15UL) ^ ((uint)entityId * 0xBF58476D1CE4E5B9UL));
        mixed = unchecked((mixed ^ (mixed >> 31)) * 0x94D049BB133111EBUL);
        mixed ^= mixed >> 29;
        ulong span = this.LongestTicks > this.ShortestTicks ? this.LongestTicks - this.ShortestTicks + 1UL : 1UL;
        return this.ShortestTicks + (uint)(mixed % span);
    }
}
