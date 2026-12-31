// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Compiled;

/// <summary>
/// A compiled ride of <c>mounts/catalog.cvg.json</c> or <c>boats/catalog.cvg.json</c>, an animal or a boat: the rig drawn
/// behind whoever it carries, the rig drawn in front of them, where they rest and how much ground or water it covers.
/// </summary>
/// <param name="ItemId">The item that calls the ride.</param>
/// <param name="Id">Blueprint identifier.</param>
/// <param name="Title">Display title.</param>
/// <param name="Accent">Accent colour.</param>
/// <param name="Behind">The rig drawn before the figure; its clips are the ride's.</param>
/// <param name="Front">The rig drawn after the figure; it plays the clips of <see cref="Behind"/>.</param>
/// <param name="SeatSouth">
/// Where the figure rests, seen from the front, in world units from the ride's own foot: the hips on an animal, the feet on
/// a boat.
/// </param>
/// <param name="SeatSide">The same seen from the side, facing east.</param>
/// <param name="SeatNorth">The same seen from behind.</param>
/// <param name="ShadowRadius">Radius of the ride's shadow and marker.</param>
/// <param name="Drive">What moves it.</param>
public sealed record CompiledRideArt(
    uint ItemId,
    string Id,
    string Title,
    ColorRgba Accent,
    CompiledVectorRig Behind,
    CompiledVectorRig Front,
    Vector2 SeatSouth,
    Vector2 SeatSide,
    Vector2 SeatNorth,
    float ShadowRadius,
    RideDrive Drive)
{
    /// <summary>Gets a boat's length on the water; 0 for an animal.</summary>
    public float Length { get; init; }

    /// <summary>Gets a boat's breadth on the water; 0 for an animal.</summary>
    public float Beam { get; init; }

    /// <summary>Gets where the blades leave the water seen from the side; empty without oars.</summary>
    public Vector2[] BladesSide { get; init; } = [];

    /// <summary>Gets the same seen from the front.</summary>
    public Vector2[] BladesSouth { get; init; } = [];

    /// <summary>Gets the same seen from behind.</summary>
    public Vector2[] BladesNorth { get; init; } = [];
}
