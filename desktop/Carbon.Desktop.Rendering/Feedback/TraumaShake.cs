// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;

namespace Carbon.Desktop.Rendering.Feedback;

/// <summary>
/// Trauma-driven camera shake (Eiserloh, GDC 2016; docs/art/combat-animation.md §1.5, §3.4). Hits add trauma in
/// <c>[0, 1]</c>, which decays linearly; the offset is trauma² × <see cref="MaxOffset"/> along smooth noise, so small hits
/// barely move the camera and stacked hits build up. Presentation only: it offsets the world view, never the simulation.
/// </summary>
public struct TraumaShake
{
    /// <summary>Largest camera offset in world units at full trauma.</summary>
    public const float MaxOffset = 3f;

    /// <summary>Trauma lost per second.</summary>
    public const float DecayPerSecond = 2.5f;

    /// <summary>Seconds a push takes to reach its full distance.</summary>
    public const float PushOutSeconds = 0.03f;

    /// <summary>Seconds a push takes to come back.</summary>
    public const float PushBackSeconds = 0.12f;

    private float _time;
    private Vector2 _push;
    private float _pushAge;

    /// <summary>Gets the current trauma in <c>[0, 1]</c>.</summary>
    public float Trauma { get; private set; }

    /// <summary>Adds <paramref name="amount"/> of trauma (clamped to 1).</summary>
    /// <param name="amount">Trauma to add.</param>
    public void Add(float amount) => this.Trauma = Math.Clamp(this.Trauma + MathF.Max(0f, amount), 0f, 1f);

    /// <summary>Kicks the view <paramref name="units"/> world units along <paramref name="direction"/> and lets it come back.</summary>
    /// <param name="direction">Direction of the blow; its length is ignored.</param>
    /// <param name="units">Distance in world units.</param>
    public void Push(Vector2 direction, float units)
    {
        if (direction.LengthSquared() <= 1e-4f)
        {
            return;
        }

        _push = Vector2.Normalize(direction) * units;
        _pushAge = 0f;
    }

    /// <summary>Advances the noise clock and decays trauma.</summary>
    /// <param name="dt">Frame seconds.</param>
    public void Update(float dt)
    {
        _time += dt;
        _pushAge += dt;
        this.Trauma = MathF.Max(0f, this.Trauma - (DecayPerSecond * dt));
    }

    /// <summary>Gets the camera offset, or zero when <paramref name="enabled"/> is off.</summary>
    /// <param name="enabled">The screen-shake setting.</param>
    /// <returns>World-unit offset.</returns>
    public readonly Vector2 Offset(bool enabled)
    {
        if (!enabled)
        {
            return Vector2.Zero;
        }

        float amp = this.Trauma * this.Trauma * MaxOffset;
        return (new Vector2(SmoothNoise(_time * 31f), SmoothNoise((_time * 27f) + 17.3f)) * amp) + (_push * this.PushShare());
    }

    /// <summary>Clears all trauma (setting turned off, world left).</summary>
    public void Reset()
    {
        this.Trauma = 0f;
        _push = Vector2.Zero;
    }

    private readonly float PushShare() => _pushAge < PushOutSeconds
        ? UiMotion.EaseOutCubic(_pushAge / PushOutSeconds)
        : 1f - UiMotion.EaseOutCubic((_pushAge - PushOutSeconds) / PushBackSeconds);

    // Sum of incommensurate sines: smooth, zero-mean, in [-1, 1].
    private static float SmoothNoise(float x) => (MathF.Sin(x) * 0.6f) + (MathF.Sin((x * 1.73f) + 1.1f) * 0.4f);
}
