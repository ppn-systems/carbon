// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Fishing.Painters;

/// <summary>
/// When a waiting float twitches. It is the client's own picture: it comes from a hash of the float's tile and a count,
/// knows nothing of the wait the server rolled, and a player who reels on it gets nothing.
/// </summary>
internal static class NibbleSchedule
{
    /// <summary>No nibble comes sooner after the cast.</summary>
    public const float FirstSeconds = 2.5f;

    /// <summary>How long one nibble lasts.</summary>
    public const float Seconds = 0.45f;

    private const float Gap = 2f;
    private const float GapSpread = 2f;
    private const int Most = 64;

    /// <summary>Gets the seed of the float on a tile.</summary>
    public static uint SeedOf(int tileX, int tileY) => unchecked((uint)(tileX * 73856093) ^ (uint)(tileY * 19349663));

    /// <summary>Gets whether a nibble runs <paramref name="age"/> seconds after the cast, and how far into it.</summary>
    public static bool TryAt(float age, uint seed, out float into)
    {
        float start = FirstSeconds + Share(seed, 0U);
        for (uint count = 1U; count <= Most && age >= start; count++)
        {
            if (age < start + Seconds)
            {
                into = age - start;
                return true;
            }

            start += Gap + (GapSpread * Share(seed, count));
        }

        into = 0f;
        return false;
    }

    // A share in [0, 1) that is the same for the same tile and count.
    private static float Share(uint seed, uint count)
    {
        uint h = unchecked((seed * 0x9E3779B9U) + (count * 0x85EBCA6BU));
        h ^= h >> 15;
        h = unchecked(h * 0x2C1B3C6DU);
        h ^= h >> 12;
        return (h & 1023U) / 1024f;
    }
}
