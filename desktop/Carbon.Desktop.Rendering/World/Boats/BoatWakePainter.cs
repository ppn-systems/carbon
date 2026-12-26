// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Boats;

/// <summary>Paints the <see cref="WakeFoam"/> of the marks in <see cref="BoatWake"/>, where there is still water.</summary>
internal static class BoatWakePainter
{
    // A cell of foam is two art pixels, so the wake is read as foam and not as scratches.
    private const int CellPixels = 2;

    private static readonly ColorRgba s_foam = new(226, 244, 255, 235);

    // The shape of a cluster as column and row steps: ragged, longer than it is tall.
    private static readonly (sbyte Along, sbyte Across)[] s_cluster = [(0, 0), (1, 0), (1, 1), (2, 1), (-1, 0)];

    /// <summary>Draws every wake on the water, whoever is aboard by now.</summary>
    /// <param name="batch">The world batch.</param>
    /// <param name="wake">The marks.</param>
    /// <param name="world">The terrain: nothing is drawn where it is not water.</param>
    /// <param name="time">Render clock in seconds.</param>
    /// <param name="still">Whether motion is reduced: a cluster then keeps its size.</param>
    public static void Draw(GeometryBatch batch, BoatWake wake, ChunkWorld2D world, float time, bool still)
    {
        ArgumentNullException.ThrowIfNull(wake);
        ArgumentNullException.ThrowIfNull(world);
        float px = PixelGround.Pixel(batch) * CellPixels;
        for (int slot = 0; slot < BoatWake.Boats; slot++)
        {
            int count = wake.CountAt(slot, time);
            for (int i = 0; i + 1 < count; i++)
            {
                WakeMark mark = wake.MarkAt(slot, i);
                if (MathF.Floor(mark.Travelled / WakeFoam.Every) == MathF.Floor(wake.MarkAt(slot, i + 1).Travelled / WakeFoam.Every))
                {
                    continue;
                }

                WakeFoam foam = WakeFoam.Of(in mark, wake.TravelledAt(slot) - mark.Travelled, time, still);
                ColorRgba colour = s_foam.WithAlpha((byte)(s_foam.A * foam.Alpha));
                Cluster(batch, px, world, foam.Port, mark.Heading, 1f, foam.Cells, colour);
                Cluster(batch, px, world, foam.Starboard, mark.Heading, -1f, foam.Cells, colour);
            }
        }
    }

    private static void Cluster(GeometryBatch batch, float px, ChunkWorld2D world, Vector2 at, Vector2 heading, float outward, int cells, ColorRgba colour)
    {
        if (world.Water.GetWaterDepthAt(at) <= 0f)
        {
            return;
        }

        Vector2 ahead = heading * px;
        Vector2 across = new Vector2(-heading.Y, heading.X) * (outward * px);
        for (int i = 0; i < cells; i++)
        {
            Vector2 cell = at - (ahead * s_cluster[i].Along) + (across * s_cluster[i].Across);
            PixelGround.Block(batch, px, (int)MathF.Round(cell.X / px), (int)MathF.Round(cell.Y / px), 1, 1, colour);
        }
    }
}
