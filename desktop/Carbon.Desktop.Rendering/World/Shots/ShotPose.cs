// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.World.Shots;

/// <summary>Which of its two pictures a shot shows now.</summary>
internal static class ShotPose
{
    /// <summary>Seconds each picture holds.</summary>
    public const float Seconds = 0.08f;

    /// <summary>Gets whether the second picture shows at <paramref name="time"/>.</summary>
    public static bool Second(ShotKind kind, float time, in ShotSettings settings)
    {
        ArgumentNullException.ThrowIfNull(kind);
        bool held = settings.ReduceMotion || (kind.Pulses && settings.ReduceFlashes);
        return !held && ((int)(time / Seconds) & 1) == 1;
    }
}
