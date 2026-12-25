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
    private static readonly ColorRgba s_foam = new(226, 244, 255, 245);

    // The ground is seen at a tilt: depth on screen is foreshortened.
    private const float Depth = 0.65f;

    /// <summary>Draws every wake on the water, whoever is aboard by now.</summary>
    /// <param name="batch">The world batch.</param>
    /// <param name="wake">The marks.</param>
    /// <param name="time">Render clock in seconds.</param>
    /// <param name="still">Whether motion is reduced: a mark then fades where it is.</param>
    public static void Draw(GeometryBatch batch, BoatWake wake, float time, bool still)
    {
        ArgumentNullException.ThrowIfNull(wake);
        float px = PixelGround.Pixel(batch);
        for (int slot = 0; slot < BoatWake.Boats; slot++)
        {
            int count = wake.CountAt(slot, time);
            for (int i = 0; i < count; i++)
            {
                Paint(batch, px, wake.MarkAt(slot, i), i, time, still);
            }
        }
    }

    private static void Paint(GeometryBatch batch, float px, in WakeMark mark, int index, float time, bool still)
    {
        float age = (time - mark.Born) / BoatWake.Seconds;
        float spread = still ? 0.5f : 0.5f + (0.5f * age);
        Vector2 side = new(-mark.Heading.Y * mark.Beam * spread, mark.Heading.X * mark.Beam * spread * Depth);
        // Bright for most of its life and gone quickly at the end; the young foam is two cells thick.
        ColorRgba colour = s_foam.WithAlpha((byte)(s_foam.A * (1f - (age * age))));
        int thick = age < 0.55f ? 2 : 1;

        // Chance by place, so a mark keeps its gaps for as long as it lives.
        int chance = Hash((int)(mark.Position.X / px), (int)(mark.Position.Y / px));
        if ((chance & 7) != 0)
        {
            Run(batch, px, mark.Position + side, mark.Heading, 4 + ((chance >> 2) & 3), thick, colour);
        }

        if (((chance >> 3) & 7) != 0)
        {
            Run(batch, px, mark.Position - side, mark.Heading, 4 + ((chance >> 4) & 3), thick, colour);
        }

        // The churned water right behind the stern.
        if (index < 5)
        {
            Vector2 aside = new Vector2(-mark.Heading.Y, mark.Heading.X * Depth) * (((chance & 3) - 1.5f) * 2f * px);
            Run(batch, px, mark.Position + aside, mark.Heading, 2 + (chance & 1), thick, colour);
        }
    }

    // A few cells on the grid along the way the boat went.
    private static void Run(GeometryBatch batch, float px, Vector2 from, Vector2 heading, int cells, int thick, ColorRgba colour)
    {
        Vector2 step = new(heading.X * px, heading.Y * px);
        for (int i = 0; i < cells; i++)
        {
            Vector2 at = from - (step * i);
            PixelGround.Block(batch, px, (int)MathF.Round(at.X / px), (int)MathF.Round(at.Y / px), thick, thick, colour);
        }
    }

    private static int Hash(int x, int y) => (int)(((uint)((x * 73856093) ^ (y * 19349663)) >> 7) & 63u);
}
