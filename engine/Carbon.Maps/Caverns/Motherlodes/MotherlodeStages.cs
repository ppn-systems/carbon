// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Caverns.Motherlodes;

/// <summary>
/// The four stages a motherlode breaks in (ADR-194 D8), read from what is left of it, so that the server, every client and
/// a stored world agree without a field of their own.
/// </summary>
public static class MotherlodeStages
{
    /// <summary>How many stages a motherlode breaks in.</summary>
    public const int Count = 4;

    /// <summary>Gets how many stages are broken off a mass with <paramref name="current"/> of <paramref name="max"/> left.</summary>
    public static int Broken(float current, float max)
    {
        if (max <= 0f || current >= max)
        {
            return 0;
        }

        if (current <= 0f)
        {
            return Count;
        }

        int broken = (int)((max - current) * Count / max);
        return Math.Clamp(broken, 0, Count - 1);
    }

    /// <summary>Gets whether the noise of breaking <paramref name="stage"/> (1 to <see cref="Count"/>) wakes a pack (D9).</summary>
    public static bool WakesPack(int stage) => stage is 2 or 3;
}
