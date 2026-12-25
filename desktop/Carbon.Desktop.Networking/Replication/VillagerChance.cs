// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Networking.Replication;

/// <summary>What is left to chance between villagers: a mix of their ids and a moment of the client's clock.</summary>
internal static class VillagerChance
{
    /// <summary>Gets a share in <c>[0, 1]</c>, the same for either order of the two ids.</summary>
    public static float Share(ulong first, ulong second, long moment)
    {
        ulong low = first < second ? first : second;
        ulong high = first < second ? second : first;
        ulong mixed = unchecked((low * 0x9E3779B97F4A7C15UL) ^ (high * 0xBF58476D1CE4E5B9UL) ^ ((ulong)moment * 0xD6E8FEB86659FD93UL));
        mixed = unchecked((mixed ^ (mixed >> 31)) * 0x94D049BB133111EBUL);
        mixed ^= mixed >> 29;
        return mixed % 1024UL / 1023f;
    }
}
