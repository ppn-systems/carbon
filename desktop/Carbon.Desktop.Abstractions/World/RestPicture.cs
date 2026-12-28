// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Maps.Building.Beds;

namespace Carbon.Desktop.Abstractions.World;

/// <summary>How a player rests as a frame draws it (ADR-206 D2): the body stays, the figure lies in the bed.</summary>
/// <param name="Mode">How the server says the player rests; <see cref="RestMode.None"/> while getting up.</param>
/// <param name="Bed">The bed the figure lies in or leaves; meaningless while <see cref="Settle"/> is 0.</param>
/// <param name="Settle">How far into the bed the figure is, 0 to 1, in equal steps of time.</param>
/// <param name="Body">Where the body stands.</param>
public readonly record struct RestPicture(RestMode Mode, BedPlace Bed, float Settle, Vector2 Body)
{
    /// <summary>Gets whether the figure is in the bed, or on its way into or out of it.</summary>
    public bool InBed => this.Settle > 0f;

    /// <summary>Gets <see cref="Settle"/> eased in and out.</summary>
    public float Eased => this.Settle * this.Settle * (3f - (2f * this.Settle));

    /// <summary>Gets the middle of the bed in world units.</summary>
    public Vector2 BedCentre(float tileSize) =>
        new((this.Bed.AnchorX + (this.Bed.Width * 0.5f)) * tileSize, (this.Bed.AnchorY + (this.Bed.Height * 0.5f)) * tileSize);

    /// <summary>
    /// Gets where the figure is for what goes with it (name, bar, bubble, a click): the body, or the bed it lies in.
    /// </summary>
    public Vector2 Anchor(float tileSize) => this.InBed ? Vector2.Lerp(this.Body, this.BedCentre(tileSize), this.Eased) : this.Body;

    /// <summary>
    /// Gets where a plate hangs from: <paramref name="standing"/>, over the head of one who stands, or
    /// <paramref name="clearance"/> above the middle of the bed's far edge, where no face of a sleeper is.
    /// </summary>
    public Vector2 Over(Vector2 standing, float tileSize, float clearance) => this.InBed
        ? Vector2.Lerp(standing, new Vector2(this.BedCentre(tileSize).X, (this.Bed.AnchorY * tileSize) - clearance), this.Eased)
        : standing;

    /// <summary>
    /// Gets the line a figure is sorted by: <paramref name="body"/>, or the foot of the bed it lies in if that is further
    /// south.
    /// </summary>
    public float Depth(float body, float tileSize) =>
        this.InBed ? MathF.Max(body, (this.Bed.AnchorY + this.Bed.Height) * tileSize) : body;
}
