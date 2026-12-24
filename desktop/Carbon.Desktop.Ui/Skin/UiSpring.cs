// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Ui.Skin;

/// <summary>
/// A damped spring that carries one number towards a target (docs/art/look.md rule 8). Each step solves the motion in
/// closed form, so the path does not depend on the frame rate and a long frame cannot blow it up. It is a mutable struct:
/// keep it in a field that is not <see langword="readonly"/>.
/// </summary>
public struct UiSpring
{
    /// <summary>Angular frequency in radians a second that <see cref="Step"/> uses when none is given.</summary>
    public const float DefaultFrequency = 30f;

    /// <summary>Damping ratio that <see cref="Step"/> uses when none is given: a small overshoot.</summary>
    public const float DefaultDamping = 0.7f;

    /// <summary>Starts at <paramref name="value"/>, moving at <paramref name="velocity"/> units a second.</summary>
    public UiSpring(float value, float velocity = 0f)
    {
        this.Value = value;
        this.Velocity = velocity;
    }

    /// <summary>Gets the current value.</summary>
    public float Value { readonly get; private set; }

    /// <summary>Gets the current speed in units a second.</summary>
    public float Velocity { readonly get; private set; }

    /// <summary>Moves towards <paramref name="target"/> by <paramref name="dt"/> seconds and returns the new value.</summary>
    /// <param name="target">Where the spring rests.</param>
    /// <param name="dt">Frame seconds; nothing moves for zero or less.</param>
    /// <param name="reduceMotion">The ReduceMotion setting: the value is the target at once.</param>
    /// <param name="frequency">Angular frequency in radians a second; higher is faster.</param>
    /// <param name="damping">Damping ratio; below 1 overshoots, 1 does not (higher values count as 1).</param>
    public float Step(float target, float dt, bool reduceMotion, float frequency = DefaultFrequency, float damping = DefaultDamping)
    {
        if (reduceMotion)
        {
            this.Value = target;
            this.Velocity = 0f;
            return target;
        }

        if (dt <= 0f)
        {
            return this.Value;
        }

        float offset = this.Value - target;
        float decayRate = MathF.Min(damping, 1f) * frequency;
        float decay = MathF.Exp(-decayRate * dt);
        if (damping < 1f)
        {
            float damped = frequency * MathF.Sqrt(1f - (damping * damping));
            (float sin, float cos) = MathF.SinCos(damped * dt);
            this.Value = target + (decay * ((offset * cos) + ((this.Velocity + (decayRate * offset)) / damped * sin)));
            this.Velocity = decay * ((this.Velocity * cos) - (((frequency * frequency * offset) + (decayRate * this.Velocity)) / damped * sin));
        }
        else
        {
            float slope = this.Velocity + (frequency * offset);
            this.Value = target + ((offset + (slope * dt)) * decay);
            this.Velocity = (this.Velocity - (frequency * slope * dt)) * decay;
        }

        return this.Value;
    }
}
