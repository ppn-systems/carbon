// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.Feedback;

/// <summary>Frame-rate independent easing for HUD meters: an exponential approach to a target and a lagging ghost trail.</summary>
internal static class MeterSmoothing
{
    /// <summary>Time constant (seconds) of the eased fill: about 63% of a change lands within one constant.</summary>
    internal const float DefaultTimeConstant = 0.08f;

    /// <summary>Below this gap the fill snaps onto its target.</summary>
    private const float SnapEpsilon = 0.001f;

    /// <summary>Ghost trail fall speed in ratio units per second.</summary>
    private const float GhostFallPerSecond = 0.55f;

    /// <summary>
    /// Eases <paramref name="current"/> toward <paramref name="target"/> over one frame of <paramref name="frameDt"/> seconds.
    /// A non-positive frame time returns <paramref name="current"/> unchanged.
    /// </summary>
    internal static float Approach(float current, float target, float frameDt, float timeConstant = DefaultTimeConstant)
    {
        if (frameDt <= 0f)
        {
            return current;
        }

        float diff = current - target;
        if (MathF.Abs(diff) < SnapEpsilon)
        {
            return target;
        }

        return target + ((current - target) * MathF.Exp(-frameDt / timeConstant));
    }

    /// <summary>
    /// Steps a ghost trail: it jumps up to <paramref name="actual"/> at once, and on a drop it falls toward
    /// <paramref name="actual"/> at a fixed rate, so the lost amount stays visible briefly.
    /// </summary>
    internal static float StepGhostRatio(float ghost, float actual, float dt)
    {
        if (actual >= ghost)
        {
            return actual;
        }

        return MathF.Max(actual, ghost - (GhostFallPerSecond * dt));
    }

    /// <summary>Seconds the lost part of the health bar shows bright before it drains.</summary>
    internal const float HitFlashSeconds = 0.09f;

    /// <summary>Seconds the health bar shakes after a hit.</summary>
    internal const float HitShakeSeconds = 0.22f;

    private const float HitShakePixels = 3f;
    private const float HitShakeCycles = 3f;

    /// <summary>Sideways offset of the health bar <paramref name="age"/> seconds after a hit: three cycles that die away.</summary>
    internal static float HitShake(float age) => age is < 0f or >= HitShakeSeconds
        ? 0f
        : HitShakePixels * (1f - (age / HitShakeSeconds)) * MathF.Sin(MathF.Tau * HitShakeCycles * (age / HitShakeSeconds));
}
