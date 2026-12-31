// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.VectorArt.Animation.Compiled;

namespace Carbon.Desktop.Rendering.World.Actors.Motion;

/// <summary>What a figure on its own feet is about this frame, for the weight of its steps and what it does while it waits.</summary>
/// <param name="Key">The figure.</param>
/// <param name="Rig">Its rig.</param>
/// <param name="Velocity">World units a second.</param>
/// <param name="AnimTime">Render clock in seconds.</param>
internal readonly record struct Stance(ulong Key, CompiledVectorRig Rig, Vector2 Velocity, float AnimTime)
{
    /// <summary>Gets whether it stands and walks on the ground, free: not carried, swimming, airborne, down or at an act.</summary>
    public bool OnFoot { get; init; }

    /// <summary>Gets whether it stands idle: no step, blow, act or hit.</summary>
    public bool Idle { get; init; }

    /// <summary>Gets whether it waits as a hero does, longer before the first small act.</summary>
    public bool Hero { get; init; }

    /// <summary>Gets whether motion is reduced, which leaves out the weight and the small acts.</summary>
    public bool ReduceMotion { get; init; }

    /// <summary>Gets whether the Low preset asks to leave the small acts out.</summary>
    public bool Low { get; init; }
}
