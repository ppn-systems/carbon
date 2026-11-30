// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;

namespace Carbon.Simulation.ECS.Components;

/// <summary>
/// Tracks an entity's vertical jump arc, cooldown, and interpolated visual elevation height in the 2.5D world.
/// Zero-allocation blittable struct component.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct JumpComponent
{
    /// <summary>Previous tick's elapsed jump time, used to evaluate continuous easing between fixed ticks.</summary>
    public float PreviousElapsedSeconds;

    /// <summary>Elapsed time since the current jump started, in seconds.</summary>
    public float ElapsedSeconds;

    /// <summary>Total airborne duration of the active jump, in seconds (0 when grounded).</summary>
    public float DurationSeconds;

    /// <summary>Maximum parabolic height offset reached at mid-jump, in world units.</summary>
    public float PeakHeight;

    /// <summary>Remaining cooldown after landing before another jump can begin, in seconds.</summary>
    public float CooldownRemaining;

    /// <summary>Previous tick's visual height offset, used for frame render interpolation.</summary>
    public float PreviousVisualHeight;

    /// <summary>Current tick's visual height offset above the ground plane, in world units.</summary>
    public float VisualHeight;

    /// <summary>Gets whether the entity is currently airborne in a jump.</summary>
    public readonly bool IsAirborne => this.DurationSeconds > 0f && this.ElapsedSeconds < this.DurationSeconds;
}
