// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Boats;

/// <summary>
/// The wake of a boat: broken runs of cells at the marks of <see cref="BoatWake"/>, which widen from the beam to twice the
/// beam and fade away where the boat was.
/// </summary>
internal static class BoatWakePainter
{
    private static readonly ColorRgba s_foam = new(214, 236, 255, 205);

    // The ground is seen at a tilt: depth on screen is foreshortened.
    private const float Depth = 0.65f;

    public static void Draw(GeometryBatch batch, BoatWake wake, in BoatScene scene)
    {
        ArgumentNullException.ThrowIfNull(wake);
        float px = PixelGround.Pixel(batch);
        float beam = scene.Boat!.Beam;
        int count = wake.CountOf(scene.Key, scene.Time);
        for (int i = 0; i < count; i++)
        {
            WakeMark mark = wake.Mark(scene.Key, i);
            float age = (scene.Time - mark.Born) / BoatWake.Seconds;
            float spread = scene.Still ? 0.5f : 0.5f + (0.5f * age);
            Vector2 side = new(-mark.Heading.Y * beam * spread, mark.Heading.X * beam * spread * Depth);
            ColorRgba colour = s_foam.WithAlpha((byte)(s_foam.A * (1f - age)));

            // Chance by place, so a mark keeps its gaps for as long as it lives.
            int chance = Hash((int)(mark.Position.X / px), (int)(mark.Position.Y / px));
            if ((chance & 3) != 0)
            {
                Run(batch, px, mark.Position + side, mark.Heading, 2 + ((chance >> 2) & 1), colour);
            }

            if (((chance >> 3) & 3) != 0)
            {
                Run(batch, px, mark.Position - side, mark.Heading, 2 + ((chance >> 5) & 1), colour);
            }

            if (i < 4 && (chance & 16) != 0)
            {
                Run(batch, px, mark.Position, mark.Heading, 1, colour);
            }
        }
    }

    // A few cells on the grid along the way the boat went.
    private static void Run(GeometryBatch batch, float px, Vector2 from, Vector2 heading, int cells, ColorRgba colour)
    {
        Vector2 step = new(heading.X * px, heading.Y * px);
        for (int i = 0; i < cells; i++)
        {
            Vector2 at = from - (step * i);
            PixelGround.Block(batch, px, (int)MathF.Round(at.X / px), (int)MathF.Round(at.Y / px), 1, 1, colour);
        }
    }

    private static int Hash(int x, int y) => (int)(((uint)((x * 73856093) ^ (y * 19349663)) >> 7) & 63u);
}
