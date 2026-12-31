// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Compiled;

namespace Carbon.Desktop.Rendering.World.Actors.Mounts;

/// <summary>The animal and the rider's place on it, resolved for one frame.</summary>
/// <param name="Mount">The animal to draw, or <see langword="null"/> when there is none.</param>
/// <param name="Bones">The pose both rigs take, valid until the next frame is prepared.</param>
/// <param name="View">The side both show.</param>
/// <param name="Mirrored">Whether they face west.</param>
/// <param name="Origin">The animal's feet.</param>
/// <param name="HeightScale">The animal's height, 1 when whole.</param>
/// <param name="Tilt">The animal's rearing tilt in radians.</param>
/// <param name="Alpha">The animal's opacity.</param>
/// <param name="RiderFoot">The foot point to draw the rider at.</param>
/// <param name="RiderClip">The clip the rider holds, or <see langword="null"/> for their own.</param>
/// <param name="RiderTilt">The rider's forward lean in radians.</param>
/// <param name="Departing">Whether the animal no longer carries anyone, so it brings its own shadow.</param>
/// <param name="HindDust">Age of the dust under the hind hooves, or negative.</param>
/// <param name="FrontDust">Age of the dust under the front hooves, or negative.</param>
/// <param name="ChangeDust">Age of the dust of getting on or off, or negative.</param>
internal readonly record struct MountScene(
    CompiledRideArt? Mount,
    BonePose[] Bones,
    RigView View,
    bool Mirrored,
    Vector2 Origin,
    float HeightScale,
    float Tilt,
    byte Alpha,
    Vector2 RiderFoot,
    string? RiderClip,
    float RiderTilt,
    bool Departing,
    float HindDust,
    float FrontDust,
    float ChangeDust);
