// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Interface;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Crafting.Drilling;

/// <summary>
/// Paints a socket not yet drilled as solid metal with its punch mark, and what the drill does to it (ADR-197 D9): the bit
/// boring, the burst that leaves the hole and the sparks of a miss. It keeps no state and allocates nothing.
/// </summary>
internal static class DrillPainter
{
    private const int Shards = 12;
    private const int Sparks = 9;

    private static readonly ColorRgba s_plate = new(104, 115, 133, 255);
    private static readonly ColorRgba s_plateLow = new(78, 87, 104, 255);
    private static readonly ColorRgba s_edgeLit = new(188, 198, 214, 255);
    private static readonly ColorRgba s_edgeDark = new(36, 42, 54, 255);
    private static readonly ColorRgba s_brush = new(255, 255, 255, 22);
    private static readonly ColorRgba s_hole = new(10, 12, 18, 255);
    private static readonly ColorRgba s_fire = new(255, 196, 92, 255);
    private static readonly ColorRgba s_fireCore = new(255, 244, 206, 255);

    /// <summary>A plate of brushed steel in the socket's cell, riveted at the corners, with the mark where a bit would go.</summary>
    public static void Plate(GeometryBatch batch, in RectangleF cell, bool chosen)
    {
        ArgumentNullException.ThrowIfNull(batch);
        RectangleF plate = new(cell.X + 4f, cell.Y + 4f, cell.Width - 8f, cell.Height - 8f);
        batch.FillRectangle(in plate, s_edgeDark);
        batch.FillRectangle(new RectangleF(plate.X + 1f, plate.Y + 1f, plate.Width - 2f, plate.Height - 2f), s_plate);
        batch.FillRectangle(new RectangleF(plate.X + 1f, plate.Y + (plate.Height * 0.5f), plate.Width - 2f, (plate.Height * 0.5f) - 1f), s_plateLow);
        batch.FillRectangle(new RectangleF(plate.X + 1f, plate.Y + 1f, plate.Width - 2f, 1f), s_edgeLit);
        batch.FillRectangle(new RectangleF(plate.X + 1f, plate.Y + 1f, 1f, plate.Height - 2f), s_edgeLit);
        for (float y = plate.Y + 5f; y < plate.Bottom - 4f; y += 5f)
        {
            batch.FillRectangle(new RectangleF(plate.X + 4f, y, plate.Width - 8f, 1f), s_brush);
        }

        Rivet(batch, new Vector2(plate.X + 4f, plate.Y + 4f));
        Rivet(batch, new Vector2(plate.Right - 4f, plate.Y + 4f));
        Rivet(batch, new Vector2(plate.X + 4f, plate.Bottom - 4f));
        Rivet(batch, new Vector2(plate.Right - 4f, plate.Bottom - 4f));

        Vector2 centre = ForgeAnvilLayout.Center(in cell);
        ColorRgba mark = chosen ? s_fireCore : s_edgeLit;
        batch.FillCircle(centre, 5f, s_edgeDark, 16);
        batch.FillCircle(centre, 2f, mark, 10);
        batch.DrawLine(centre - new Vector2(10f, 0f), centre - new Vector2(6f, 0f), mark, 2f);
        batch.DrawLine(centre + new Vector2(6f, 0f), centre + new Vector2(10f, 0f), mark, 2f);
        batch.DrawLine(centre - new Vector2(0f, 10f), centre - new Vector2(0f, 6f), mark, 2f);
        batch.DrawLine(centre + new Vector2(0f, 6f), centre + new Vector2(0f, 10f), mark, 2f);
    }

    /// <summary>The bit turning into the plate from above, with the chips it throws.</summary>
    public static void Boring(in ForgeFrame frame, in RectangleF cell, CompiledItemVectorArt? bit, float time)
    {
        GeometryBatch batch = frame.Window.Geometry;
        bool still = frame.Window.ReduceMotion;
        Vector2 centre = ForgeAnvilLayout.Center(in cell);
        float shake = still ? 0f : MathF.Round(MathF.Sin(time * 61f));
        float press = still ? 0f : MathF.Min(6f, time * 9f);
        batch.FillCircle(centre, 3f + MathF.Min(4f, time * 5f), s_hole, 14);
        if (bit is not null)
        {
            // The icon points down and left: its tip lands on the mark.
            Vector2 at = centre + new Vector2(13f + shake, -(19f - press));
            InterfaceArt.Gear(batch, bit, at, 34f, 0, default, frame.Window.AnimTime, frame.Sheen);
        }

        if (!still)
        {
            for (int i = 0; i < Sparks; i++)
            {
                float age = ((time * 2.6f) + (i * 0.37f)) % 1f;
                Spark(batch, centre, (i * 0.73f) + 3.5f, 6f + (age * 26f), 14f * age * age, 1f - age);
            }
        }
    }

    /// <summary>The plate bursting off the new hole.</summary>
    public static void Burst(in ForgeFrame frame, in RectangleF cell, float share)
    {
        GeometryBatch batch = frame.Window.Geometry;
        Vector2 centre = ForgeAnvilLayout.Center(in cell);
        float left = 1f - share;
        if (!frame.Window.ReduceMotion)
        {
            float radius = 10f + (48f * UiMotion.EaseInCubic(1f - left));
            batch.DrawCircle(centre, radius, s_fire.WithAlpha((byte)(255f * left)), 32, 3f * left);
            float ray = MathF.Max(0f, 1f - (share * 2f));
            for (int i = 0; i < Shards / 2 && ray > 0f; i++)
            {
                Vector2 way = new(MathF.Cos(i * MathF.Tau / (Shards / 2)), MathF.Sin(i * MathF.Tau / (Shards / 2)));
                batch.DrawLine(centre + (way * (14f + (40f * share))), centre + (way * (30f + (60f * share))), s_fireCore.WithAlpha((byte)(230f * ray)), 3f * ray);
            }

            for (int i = 0; i < Shards; i++)
            {
                float angle = (i * MathF.Tau / Shards) + 0.26f;
                float out_ = 14f + (44f * share) + (i % 3 * 6f * share);
                Vector2 at = centre + new Vector2(MathF.Cos(angle) * out_, (MathF.Sin(angle) * out_) + (30f * share * share));
                float side = MathF.Max(1f, 6f * left);
                batch.FillRectangle(new RectangleF(at.X - (side * 0.5f), at.Y - (side * 0.5f), side, side), (i % 2 == 0 ? s_edgeLit : s_fire).WithAlpha((byte)(255f * left)));
            }
        }

        byte flash = (byte)((frame.ReduceFlashes ? 60f : 190f) * MathF.Max(0f, 1f - (share * 2.5f)));
        if (flash > 0)
        {
            batch.FillCircle(centre, 26f, s_fireCore.WithAlpha(flash), 24);
        }
    }

    /// <summary>The bit skating off: a few sparks fall and the plate stays.</summary>
    public static void Miss(in ForgeFrame frame, in RectangleF cell, float share)
    {
        GeometryBatch batch = frame.Window.Geometry;
        Vector2 centre = ForgeAnvilLayout.Center(in cell);
        float left = 1f - share;
        if (frame.Window.ReduceMotion)
        {
            batch.DrawCircle(centre, 9f, s_fire.WithAlpha((byte)(200f * left)), 24, 2f);
            return;
        }

        float skid = MathF.Max(0f, 1f - (share * 3f));
        batch.FillCircle(centre, 14f, s_fire.WithAlpha((byte)((frame.ReduceFlashes ? 50f : 120f) * skid)), 20);
        for (int i = 0; i < Sparks * 2; i++)
        {
            float side = (i % 2 == 0 ? -1f : 1f) * (0.15f + (i * 0.065f));
            float reach = 18f + (share * (34f + (i % 5 * 8f)));
            Spark(batch, centre, side < 0f ? MathF.PI - side : side, reach, 52f * share * share, left);
        }
    }

    private static void Spark(GeometryBatch batch, Vector2 from, float angle, float reach, float drop, float life)
    {
        Vector2 way = new(MathF.Cos(angle), -MathF.Abs(MathF.Sin(angle)));
        Vector2 head = from + (way * reach) + new Vector2(0f, drop);
        byte alpha = (byte)(255f * Math.Clamp(life, 0f, 1f));
        batch.DrawLine(head - (way * 11f * life), head, s_fire.WithAlpha(alpha), 2.5f);
        batch.FillCircle(head, 1.8f, s_fireCore.WithAlpha(alpha), 8);
    }

    private static void Rivet(GeometryBatch batch, Vector2 at)
    {
        batch.FillCircle(at, 2f, s_edgeDark, 8);
        batch.FillCircle(at - new Vector2(0.5f, 0.5f), 1f, s_edgeLit, 6);
    }
}
