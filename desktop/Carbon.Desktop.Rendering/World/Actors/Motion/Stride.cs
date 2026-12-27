// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.VectorArt.Animation;

namespace Carbon.Desktop.Rendering.World.Actors.Motion;

/// <summary>
/// The walk phase of one figure: it advances by the distance moved, so feet do not slide at any speed, and picks
/// <c>run</c> over <c>walk</c> for a figure that moves fast (ADR-063).
/// </summary>
internal struct Stride
{
    /// <summary>Stride per walk loop, in rig world heights, for a walk clip without <c>strideLength</c>.</summary>
    public const float FallbackStrideHeights = 2.5f;

    /// <summary>Speed, as a multiple of the walk clip's own speed, above which a rig runs.</summary>
    public const float RunStrideRatio = 1.3f;

    // Speed share above RunStrideRatio over which the procedural lean reaches full strength.
    private const float RunLeanRamp = 0.4f;

    // Exponential smoothing rate of the speed (per second); remote velocities are estimated and noisy.
    private const float MotionSmoothingRate = 12f;

    public const string WalkClip = "walk";
    public const string RunClip = "run";

    private bool _started;
    private float _phase;
    private float _speed;
    private float _at;

    /// <summary>Advances the stride of figure <paramref name="key"/> and picks its clip.</summary>
    /// <param name="key">The figure, which staggers the first phase so neighbours do not step in lockstep.</param>
    /// <param name="rig">Its rig.</param>
    /// <param name="walk">The rig's walk clip.</param>
    /// <param name="speed">World units a second.</param>
    /// <param name="animTime">Render clock in seconds.</param>
    public LocomotionSample Advance(ulong key, CompiledVectorRig rig, CompiledVectorAnimation walk, float speed, float animTime)
    {
        if (!_started)
        {
            _started = true;
            _phase = key % 7 * 0.13f % 1f;
            _speed = speed;
            _at = animTime;
        }

        float dt = Math.Clamp(animTime - _at, 0f, 0.1f);
        _at = animTime;
        _speed += (speed - _speed) * MathF.Min(1f, dt * MotionSmoothingRate);

        float walkSpeed = Of(walk, rig) / walk.Duration;
        bool fast = _speed > walkSpeed * RunStrideRatio;
        CompiledVectorAnimation clip = walk;
        string clipName = WalkClip;
        if (fast && rig.TryGetAnimation(RunClip, out CompiledVectorAnimation? run))
        {
            clip = run;
            clipName = RunClip;
        }

        _phase = AdvancePhase(_phase, _speed * dt, Of(clip, rig));
        float lean = fast && clip == walk
            ? Math.Clamp(((_speed / walkSpeed) - RunStrideRatio) / RunLeanRamp, 0f, 1f)
            : 0f;
        return new LocomotionSample(clipName, _phase * clip.Duration, lean);
    }

    /// <summary>Advances a stride phase <c>[0..1)</c> by <paramref name="distance"/> over <paramref name="stride"/>.</summary>
    public static float AdvancePhase(float phase, float distance, float stride)
    {
        float next = phase + (distance / MathF.Max(1f, stride));
        return next - MathF.Floor(next);
    }

    /// <summary>Gets the clip's stride, or <see cref="FallbackStrideHeights"/> rig heights when the clip sets none.</summary>
    public static float Of(CompiledVectorAnimation clip, CompiledVectorRig rig) =>
        clip.StrideLength > 0f ? clip.StrideLength : rig.WorldHeight * FallbackStrideHeights;
}
