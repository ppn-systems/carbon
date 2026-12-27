// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Combat;

/// <summary>How reflected thorns damage adds up (ADR-052).</summary>
public static class ThornsRule
{
    /// <summary>
    /// Adds <paramref name="share"/>, the part of one hit that reflects, to what <paramref name="carry"/> already owes. A
    /// small share is under a point, so only whole points are reflected and the rest stays owed.
    /// </summary>
    /// <returns>The whole points to reflect now, which may be none.</returns>
    public static float TakeWholePoints(float carry, float share, out float left)
    {
        float owed = carry + share;
        float whole = MathF.Floor(owed);
        left = owed - whole;
        return whole;
    }
}
