// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Compiled.Rigs;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;

namespace Carbon.Desktop.Rendering.World.Boats;

/// <summary>Where a sailor stands on a boat: aft, at the oars or the tiller, which is also how far their name moves.</summary>
internal static class BoatSeat
{
    /// <summary>Gets the sailor's place relative to the hull's point for a boat facing <paramref name="direction"/>.</summary>
    public static Vector2 Of(CompiledRideArt boat, Direction8 direction)
    {
        ArgumentNullException.ThrowIfNull(boat);
        Vector2 seat = RigPoser.ViewOf(direction) switch
        {
            RigView.Side => boat.SeatSide,
            RigView.Back => boat.SeatNorth,
            RigView.Front or _ => boat.SeatSouth,
        };
        return VectorRigRenderer.IsMirrored(direction) ? new Vector2(-seat.X, seat.Y) : seat;
    }
}
