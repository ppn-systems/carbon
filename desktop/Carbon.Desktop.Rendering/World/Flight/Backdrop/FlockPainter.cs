// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics.Particles;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Flight.Backdrop;

/// <summary>Draws the birds of a flight by day and twilight, the figure of the town's (<see cref="BirdFigure"/>).</summary>
internal static class FlockPainter
{
    private static readonly ColorRgba s_bird = new(0x26, 0x2A, 0x4C);

    /// <summary>The pale underside of a bird.</summary>
    internal static readonly ColorRgba Belly = new(0xC8, 0xD4, 0xEE);

    public static void Paint(ICellCanvas canvas, in FlightView view, float travel, float time, bool ascending)
    {
        for (int i = 0; i < FlockPath.Count; i++)
        {
            Vector2 at = FlockPath.Place(in view, i, travel, ascending);
            BirdFigure.Draw(canvas, (int)at.X, (int)at.Y, FlockPath.Wing(i, time), s_bird, Belly);
        }
    }
}
