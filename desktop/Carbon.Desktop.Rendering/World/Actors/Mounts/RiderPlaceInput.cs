// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Compiled.Rigs;

namespace Carbon.Desktop.Rendering.World.Actors.Mounts;

/// <summary>What decides a rider's place this frame.</summary>
/// <param name="Mount">The animal.</param>
/// <param name="View">The side both show.</param>
/// <param name="Mirrored">Whether they face west.</param>
/// <param name="Ground">The ground under the rider.</param>
/// <param name="BackNow">How far the animal's back stands from rest, in world units.</param>
/// <param name="BackLate">How far it stood a moment ago.</param>
/// <param name="Carries">Whether the animal is still ridden.</param>
/// <param name="Galloping">Whether it gallops.</param>
/// <param name="Change">The change under way, if any.</param>
internal readonly record struct RiderPlaceInput(
    CompiledRideArt Mount,
    RigView View,
    bool Mirrored,
    Vector2 Ground,
    float BackNow,
    float BackLate,
    bool Carries,
    bool Galloping,
    MountChangeSample? Change);
