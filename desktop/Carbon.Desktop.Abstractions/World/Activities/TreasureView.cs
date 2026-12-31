// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Treasure;

namespace Carbon.Desktop.Abstractions.World.Activities;

/// <summary>
/// The local player's own treasure hunt (ADR-088), as the server last reported it. The client never knows the tile: only
/// a circle somewhere around it.
/// </summary>
/// <param name="Event">The last thing the server said; <see cref="TreasureEvent.None"/> when there is nothing to show.</param>
/// <param name="Tier">Map tier of the running hunt.</param>
/// <param name="CentreX">Tile X of the circle's centre.</param>
/// <param name="CentreY">Tile Y of the circle's centre.</param>
/// <param name="RadiusTiles">Radius of the circle; <c>0</c> without a running hunt.</param>
public readonly record struct TreasureView(TreasureEvent Event, byte Tier, int CentreX, int CentreY, ushort RadiusTiles)
{
    /// <summary>Gets whether a hunt is running and has a circle.</summary>
    public bool IsHunting => this.RadiusTiles > 0;

    /// <summary>Gets whether a dig can be asked: not while the spade is in the ground or the guards stand.</summary>
    public bool CanDig => this.IsHunting && this.Event is not (TreasureEvent.Digging or TreasureEvent.Guarded);

    /// <summary>Gets whether the tracker has something to show.</summary>
    public bool IsShown => this.IsHunting || this.Event == TreasureEvent.Searching;
}
