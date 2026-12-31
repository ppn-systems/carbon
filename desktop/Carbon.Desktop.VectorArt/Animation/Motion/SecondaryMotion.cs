// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt.Compiled.Rigs;

namespace Carbon.Desktop.VectorArt.Animation.Motion;

/// <summary>
/// Damped angular spring for secondary motion on the Cape and Tail bones (ADR-063): the bone lags behind movement and
/// overshoots when the actor stops. It integrates in fixed <see cref="SubStepSeconds"/> steps with the remainder carried
/// to the next frame, so the result does not depend on the frame rate.
/// </summary>
public static class SecondaryMotion
{
    /// <summary>Fixed integration step in seconds.</summary>
    public const float SubStepSeconds = 1f / 120f;

    /// <summary>Longest frame gap integrated; a longer gap (a hitch or a tab-out) is clamped.</summary>
    public const float MaxFrameSeconds = 0.1f;

    // Frame times summed in float land a hair under a whole step; without the tolerance a split frame loses a step.
    private const float StepTolerance = 1e-6f;

    /// <summary>Gets the spring's rest target for an actor moving forward at <paramref name="forwardSpeed"/>.</summary>
    /// <param name="config">Spring settings.</param>
    /// <param name="forwardSpeed">Speed along the facing, world units per second (negative when backing off).</param>
    /// <returns>Target rotation offset in radians.</returns>
    public static float Target(in SecondaryMotionConfig config, float forwardSpeed) => -config.VelocityGain * forwardSpeed;

    /// <summary>Advances <paramref name="state"/> toward <paramref name="target"/> by <paramref name="dt"/> seconds.</summary>
    /// <param name="state">Spring state, changed in place.</param>
    /// <param name="config">Spring settings.</param>
    /// <param name="target">Target rotation offset in radians.</param>
    /// <param name="dt">Frame seconds.</param>
    public static void Step(ref SpringState state, in SecondaryMotionConfig config, float target, float dt)
    {
        state.Accumulator += System.Math.Clamp(dt, 0f, MaxFrameSeconds);
        while (state.Accumulator >= SubStepSeconds - StepTolerance)
        {
            // Semi-implicit Euler: velocity first, then angle, which keeps a stiff spring stable at this step.
            float accel = (config.Stiffness * (target - state.Angle)) - (config.Damping * state.Velocity);
            state.Velocity += accel * SubStepSeconds;
            state.Angle += state.Velocity * SubStepSeconds;
            state.Accumulator -= SubStepSeconds;
        }
    }

    /// <summary>Angular spring state: rotation offset, its velocity, and the time not yet integrated.</summary>
    public struct SpringState
    {
        /// <summary>Gets or sets the rotation offset in radians.</summary>
        public float Angle { get; set; }

        /// <summary>Gets or sets the angular velocity in radians per second.</summary>
        public float Velocity { get; set; }

        /// <summary>Gets or sets the seconds carried to the next step.</summary>
        public float Accumulator { get; set; }
    }
}
