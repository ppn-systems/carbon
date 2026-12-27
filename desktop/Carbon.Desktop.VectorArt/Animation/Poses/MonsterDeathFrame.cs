// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.VectorArt.Animation.Poses;

/// <summary>How a dying monster is drawn at one moment (see <see cref="MonsterDeathPose"/>).</summary>
/// <param name="HitFlash">White tint strength, before the ReduceFlashes setting.</param>
/// <param name="Scale">Width and height multipliers.</param>
/// <param name="Fall">How far into the fall of its build's gesture it is <c>[0..1]</c>; 0 for one that does not fall.</param>
/// <param name="Push">World units it is moved along the blow.</param>
/// <param name="Lift">World units it is off the ground.</param>
/// <param name="Tremble">-1, 0 or 1: the side it shakes to, in cells.</param>
/// <param name="Opacity">Alpha multiplier; 0 means there is nothing left to draw.</param>
/// <param name="Light">Share of the light it gave off while alive.</param>
public readonly record struct MonsterDeathFrame(
    float HitFlash,
    Vector2 Scale,
    float Fall,
    float Push,
    float Lift,
    int Tremble,
    float Opacity,
    float Light)
{
    /// <summary>Gets whether the body goes down, and so is seen from the side.</summary>
    public bool Falls { get; init; }
}
