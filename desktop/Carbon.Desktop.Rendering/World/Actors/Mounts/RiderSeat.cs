// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Compiled.Rigs;

namespace Carbon.Desktop.Rendering.World.Actors.Mounts;

/// <summary>Where a rider sits: the seat point of the mount and how far it lifts the figure and its name.</summary>
internal static class RiderSeat
{
    /// <summary>Height of a hero's hips above their feet, in world units.</summary>
    public const float HipHeight = 11f;

    /// <summary>Forward lean of a rider seen from the side at the gallop, in radians (8 degrees).</summary>
    public const float GallopLean = 8f * MathF.PI / 180f;

    /// <summary>Gets how far the saddle lifts its rider, and with them the name over their head.</summary>
    /// <param name="mount">The mount.</param>
    public static float Lift(CompiledRideArt mount)
    {
        ArgumentNullException.ThrowIfNull(mount);
        return -mount.SeatSouth.Y - HipHeight;
    }

    /// <summary>Gets the seat of a view relative to the animal's feet; a mirrored view faces west.</summary>
    /// <param name="mount">The mount.</param>
    /// <param name="view">The view drawn.</param>
    /// <param name="mirrored">Whether the view is mirrored.</param>
    public static Vector2 Of(CompiledRideArt mount, RigView view, bool mirrored)
    {
        ArgumentNullException.ThrowIfNull(mount);
        Vector2 seat = view switch
        {
            RigView.Side => mount.SeatSide,
            RigView.Back => mount.SeatNorth,
            RigView.Front or _ => mount.SeatSouth,
        };
        return mirrored ? new Vector2(-seat.X, seat.Y) : seat;
    }

    /// <summary>
    /// Gets the foot point to draw the rider at, so their hips rest on the seat: <paramref name="tilt"/> turns the figure
    /// about that point.
    /// </summary>
    /// <param name="seat">The seat in the world.</param>
    /// <param name="tilt">The figure's tilt in radians.</param>
    public static Vector2 FootUnder(Vector2 seat, float tilt)
    {
        (float sin, float cos) = MathF.SinCos(tilt);

        // The hips stand HipHeight above the foot, so the turned figure carries them aside and a little down.
        return seat - new Vector2(HipHeight * sin, -HipHeight * cos);
    }
}
