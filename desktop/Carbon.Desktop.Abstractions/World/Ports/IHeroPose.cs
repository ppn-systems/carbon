// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;

namespace Carbon.Desktop.Abstractions.World.Ports;

/// <summary>How the local player is posed right now: facing, aim, the running action and the flashes after a hit.</summary>
public interface IHeroPose
{
    /// <summary>Gets what lying in bed offers: sleeping the night through (ADR-200).</summary>
    IHeroSleep Sleep { get; }

    /// <summary>Gets the normalized facing direction of the local player.</summary>
    Vector2 Facing { get; }

    /// <summary>Gets the normalized direction vector of the most recent swing/attack.</summary>
    Vector2 AimDirection { get; }

    /// <summary>Gets the semantic visual action state for vector rig animation and VFX selection.</summary>
    ActionState Action { get; }

    /// <summary>Gets remaining visual swing arc timer in seconds (&gt; 0 while swinging).</summary>
    float SwingTimer { get; }

    /// <summary>Gets remaining white hit-flash seconds when the local player takes damage.</summary>
    float HitFlashTimer { get; }

    /// <summary>Gets the seconds left on the red damage vignette (&gt; 0 just after the local player took damage).</summary>
    float VignetteTimer => 0f;

    /// <summary>Seconds the red frame of a hit lasts: the timer starts here and the frame fades over it.</summary>
    const float HitVignetteFadeSeconds = 0.45f;
}
