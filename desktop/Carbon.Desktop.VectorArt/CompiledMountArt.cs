// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt;

/// <summary>
/// A compiled mount of <c>mounts/catalog.cvg.json</c>: the rig drawn behind the rider, the rig drawn in front of them,
/// where they sit and how wide the animal stands.
/// </summary>
/// <param name="ItemId">The item that calls the mount.</param>
/// <param name="Id">Blueprint identifier.</param>
/// <param name="Title">Display title.</param>
/// <param name="Accent">Accent colour.</param>
/// <param name="Behind">The rig drawn before the rider; its clips are the animal's.</param>
/// <param name="Front">The rig drawn after the rider; it plays the clips of <see cref="Behind"/>.</param>
/// <param name="SeatSouth">Where the rider's hips rest, seen from the front, in world units from the ground.</param>
/// <param name="SeatSide">The same seen from the side, facing east.</param>
/// <param name="SeatNorth">The same seen from behind.</param>
/// <param name="ShadowRadius">Radius of the animal's shadow and marker.</param>
public sealed record CompiledMountArt(
    uint ItemId,
    string Id,
    string Title,
    ColorRgba Accent,
    CompiledVectorRig Behind,
    CompiledVectorRig Front,
    Vector2 SeatSouth,
    Vector2 SeatSide,
    Vector2 SeatNorth,
    float ShadowRadius);
