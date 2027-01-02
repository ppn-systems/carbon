// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.App.Abstractions.World.Views;

/// <summary>A charge the server told of, from its throw until the last smoke of its blast is gone.</summary>
/// <param name="Number">One for each charge, counted up.</param>
/// <param name="From">Where it was thrown from.</param>
/// <param name="At">Where it lies and goes off.</param>
/// <param name="ReachTiles">The radius of its blast in tiles.</param>
/// <param name="Age">Seconds since it was told.</param>
/// <param name="FuseSeconds">The age at which it goes off.</param>
public readonly record struct ChargeView(uint Number, Vector2 From, Vector2 At, float ReachTiles, float Age, float FuseSeconds)
{
    /// <summary>Gets the seconds left on the fuse; negative once it has gone off.</summary>
    public float SecondsToBlast => this.FuseSeconds - this.Age;
}
