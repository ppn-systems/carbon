// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Primitives.Hashing;

namespace Carbon.Desktop.Networking.Core.Companions;

/// <summary>What is left to chance between villagers: a mix of their ids and a moment of the client's clock.</summary>
internal static class VillagerChance
{
    /// <summary>Gets a share in <c>[0, 1]</c>, the same for either order of the two ids.</summary>
    public static float Share(ulong first, ulong second, long moment)
    {
        ulong low = first < second ? first : second;
        ulong high = first < second ? second : first;
        ulong mixed = SpatialHash.Hash(unchecked((ulong)moment), unchecked((int)low), unchecked((int)high));
        return mixed % 1024UL / 1023f;
    }
}
