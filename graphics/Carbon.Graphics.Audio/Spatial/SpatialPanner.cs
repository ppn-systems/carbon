// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Graphics.Audio.Spatial;

/// <summary>
/// 2D positional audio relative to the camera (ADR-057): stereo pan from the horizontal offset and a smooth distance
/// roll-off to silence at the cue's maximum distance, where the voice is culled.
/// </summary>
public static class SpatialPanner
{
    /// <summary>Distance (world pixels) inside which a sound plays at full volume.</summary>
    public const float ReferenceDistance = 96f;

    /// <summary>Strongest pan applied, so off-screen sounds never collapse into one ear.</summary>
    public const float MaxPan = 0.85f;

    /// <summary>Computes gain and pan for a source.</summary>
    /// <param name="listener">Listener (camera centre) in world pixels.</param>
    /// <param name="source">Source position in world pixels.</param>
    /// <param name="maxDistance">Distance at which the source becomes silent.</param>
    /// <param name="gain">Distance gain in <c>0..1</c>.</param>
    /// <param name="pan">Stereo pan in <c>-1..1</c> (left..right).</param>
    /// <returns><see langword="false"/> when the source is beyond <paramref name="maxDistance"/> (cull it).</returns>
    public static bool Compute(Vector2 listener, Vector2 source, float maxDistance, out float gain, out float pan)
    {
        Vector2 delta = source - listener;
        float distance = delta.Length();
        float max = MathF.Max(ReferenceDistance + 1f, maxDistance);
        pan = Math.Clamp(delta.X / (max * 0.5f), -1f, 1f) * MaxPan;
        if (distance >= max)
        {
            gain = 0f;
            return false;
        }

        if (distance <= ReferenceDistance)
        {
            gain = 1f;
            return true;
        }

        float t = 1f - ((distance - ReferenceDistance) / (max - ReferenceDistance));
        gain = t * t;
        return true;
    }
}
