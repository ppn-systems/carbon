// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Application.World.Combat;

/// <summary>Which way an act points: from the player to where they clicked, or to the east when that is on them.</summary>
internal static class AimDirection
{
    public static Vector2 Of(Vector2 from, Vector2 clicked)
    {
        Vector2 raw = clicked - from;
        return raw.LengthSquared() > 1e-4f ? Vector2.Normalize(raw) : Vector2.UnitX;
    }
}
