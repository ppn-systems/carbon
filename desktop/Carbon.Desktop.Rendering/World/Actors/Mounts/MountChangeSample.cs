// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Graphics.Animation.Directions;

namespace Carbon.Desktop.Rendering.World.Actors.Mounts;

/// <summary>What a change looks like at one moment.</summary>
/// <param name="Kind">Which change.</param>
/// <param name="Mount">The animal.</param>
/// <param name="Foot">Where the animal stood when the change began.</param>
/// <param name="Facing">Which way it faced.</param>
/// <param name="Alpha">The animal's opacity, 0 to 1.</param>
/// <param name="Height">The animal's height scale.</param>
/// <param name="Dip">World units the animal gives under the rider.</param>
/// <param name="Seated">How far into the saddle the rider is, 0 (on the ground) to 1.</param>
/// <param name="Hop">World units the rider is above the straight way between ground and saddle.</param>
/// <param name="Sitting">Whether a thrown rider still sits where they landed.</param>
/// <param name="Rear">How far the animal rears, 0 to 1.</param>
/// <param name="Run">World units it has run off.</param>
/// <param name="Dust">Age of the dust, 0 to 1, or negative.</param>
internal readonly record struct MountChangeSample(
    MountChangeKind Kind,
    CompiledRideArt Mount,
    Vector2 Foot,
    Direction8 Facing,
    float Alpha,
    float Height,
    float Dip,
    float Seated,
    float Hop,
    bool Sitting,
    float Rear,
    float Run,
    float Dust);
