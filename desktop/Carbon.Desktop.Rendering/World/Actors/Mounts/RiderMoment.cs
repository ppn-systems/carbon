// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Graphics.Animation.Directions;

namespace Carbon.Desktop.Rendering.World.Actors.Mounts;

/// <summary>A rider as the presenters know them this frame.</summary>
/// <param name="Key">The rider's animation key.</param>
/// <param name="Ridden">The animal they ride, or <see langword="null"/> on foot.</param>
/// <param name="Foot">The ground under them, lifted by any jump.</param>
/// <param name="Direction">The octant they face.</param>
/// <param name="Velocity">World units per second.</param>
/// <param name="Acting">Whether an action plays.</param>
/// <param name="Effects">Their visual effects, which tell a thrown rider from one who got off.</param>
/// <param name="CanChange">Whether they stand in the world alive and able to get on or off.</param>
internal readonly record struct RiderMoment(
    ulong Key,
    CompiledRideArt? Ridden,
    Vector2 Foot,
    Direction8 Direction,
    Vector2 Velocity,
    bool Acting,
    ActorVisualEffectMask Effects,
    bool CanChange);
