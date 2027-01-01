// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Rendering.Cells;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.World.Sky.Clouds;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Rendering.World.Actors.Clouds;

/// <summary>
/// Draws the cloud of a flyer in art pixels: lumps with a scalloped underside, lit from the upper left, in two passes so
/// that the figure stands in it. The part behind is drawn before the figure, and the lip over its soles after it.
/// </summary>
internal sealed class FlightCloudPainter
{
    private const int Columns = 48;
    private const int Rows = 22;
    private const int Left = Columns / 2;
    private const int Top = 9;

    // What a cell of the mask holds: none, or one of the three values, later lumps over earlier ones.
    private const byte Empty = 0;
    private const byte Under = 1;
    private const byte Body = 2;
    private const byte Lit = 3;

    // Centre and half widths of each lump in cells from the point under the soles, painted in this order: the puffs that
    // stand beside the ankles first, then the ones in front of them and the round underside.
    private static readonly (float X, float Y, float Rx, float Ry)[] s_lumps =
    [
        (-5.0f, -1.6f, 4.0f, 4.0f),
        (5.4f, -1.2f, 3.8f, 3.7f),
        (-8.4f, 0.8f, 3.5f, 3.0f),
        (8.8f, 1.1f, 3.2f, 2.7f),
        (0.4f, -0.4f, 4.6f, 3.6f),
        (-4.6f, 1.8f, 3.8f, 2.9f),
        (4.6f, 2.0f, 3.6f, 2.8f),
        (0.0f, 2.5f, 3.8f, 3.0f),
    ];

    // Fewer and smaller on Low.
    private static readonly (float X, float Y, float Rx, float Ry)[] s_plain =
    [
        (-4.2f, -0.8f, 3.8f, 3.6f),
        (4.4f, -0.4f, 3.6f, 3.2f),
        (-6.4f, 1.4f, 2.8f, 2.4f),
        (6.8f, 1.5f, 2.8f, 2.4f),
        (0.2f, 1.2f, 7.2f, 2.8f),
    ];

    private GeometryBatch? _batch;
    private GeometryCellCanvas? _canvas;

    /// <summary>Draws the wisps and what of the cloud lies behind the figure.</summary>
    public void DrawBehind(GeometryBatch batch, in CloudScene scene)
    {
        if (scene.Shows)
        {
            this.DrawWisps(batch, in scene);
            this.Draw(batch, in scene, front: false);
        }
    }

    /// <summary>Draws the lip over the soles; a cloud that comes apart has none.</summary>
    public void DrawFront(GeometryBatch batch, in CloudScene scene)
    {
        if (scene.Shows && scene.Attached)
        {
            this.Draw(batch, in scene, front: true);
        }
    }

    // The soles sink one or two cells: the lip is not a straight edge across them.
    private static int LipRow(int column) => ((column + 63) % 6) is 0 or 1 or 2 ? -2 : -1;

    private static float Ease(float t) => t * t * (3f - (2f * t));

    // Paints every lump into the mask; apart and small while the cloud gathers or comes apart.
    private static void Mask(in CloudScene scene, Span<byte> mask)
    {
        ReadOnlySpan<(float X, float Y, float Rx, float Ry)> lumps = scene.Plain ? s_plain : s_lumps;
        float whole = scene.Still ? 1f : Ease(scene.Presence);
        float apart = (1f - whole) * 1.3f;
        float size = 0.3f + (0.7f * whole);

        // Scraps are long and low, as wisps are; they round out as they meet.
        float flat = 0.5f + (0.5f * whole);

        // A tail of cloud drawn out behind a fast flight, under the body.
        float speed = scene.Stretch.Length();
        if (speed > 0.25f && whole > 0.5f && !scene.Plain)
        {
            // Sideways it is a tail; up and down it stays small, or it would hang like a drop.
            Vector2 way = scene.Stretch / speed;
            float along = way.X * (8f + (speed * 5f));
            float bulk = speed * (0.3f + (0.7f * MathF.Abs(way.X)));
            Puff(mask, along, 1.6f + way.Y, 3.4f * bulk, 2.5f * bulk);
            Puff(mask, along * 0.74f, 1.3f + way.Y, 4.2f * bulk, 3f * bulk);
        }

        for (int i = 0; i < lumps.Length; i++)
        {
            (float x, float y, float rx, float ry) = lumps[i];
            float breath = scene.Still
                ? 0f
                : MathF.Sin((scene.Breath * MathF.Tau / FlightCloudLook.BreathSeconds) + (i * 1.9f)) * FlightCloudLook.BreathCells;

            // The side that trails is drawn out, the side that leads holds back.
            float trail = scene.Stretch.X * x > 0f ? 1f : 0.2f;
            float cx = (x * (1f + apart)) + (scene.Stretch.X * FlightCloudLook.StretchCells * trail) + scene.Lag.X;
            float cy = y + (apart * (y - 1f)) + (scene.Stretch.Y * FlightCloudLook.StretchRows * (0.4f + (MathF.Abs(x) / 10f)))
                + Math.Clamp(scene.Lag.Y, 0f, 1f);
            Puff(mask, cx, cy, (rx + breath) * size, (ry + (breath * 0.5f)) * size * flat);
        }
    }

    // One lump of three values: the underside, the body a row and a half above it, and the light to its upper left.
    private static void Puff(Span<byte> mask, float cx, float cy, float rx, float ry)
    {
        Disc(mask, cx, cy, rx, ry, Under);
        Disc(mask, cx - 0.3f, cy - 1.3f, rx - 0.4f, ry - 0.7f, Body);
        Disc(mask, cx - (rx * 0.25f), cy - (ry * 0.32f) - 1f, rx * 0.58f, ry * 0.48f, Lit);
    }

    // The two upper values only recolour what the lump's underside covers.
    private static void Disc(Span<byte> mask, float cx, float cy, float rx, float ry, byte value)
    {
        if (rx < 0.5f || ry < 0.5f)
        {
            return;
        }

        int first = Math.Max(-Top, (int)MathF.Floor(cy - ry));
        int last = Math.Min(Rows - Top - 1, (int)MathF.Ceiling(cy + ry));
        for (int row = first; row <= last; row++)
        {
            float dy = (row + 0.5f - cy) / ry;
            for (int column = Math.Max(-Left, (int)MathF.Floor(cx - rx)); column <= Math.Min(Left - 1, (int)MathF.Ceiling(cx + rx)); column++)
            {
                float dx = (column + 0.5f - cx) / rx;
                int at = ((row + Top) * Columns) + column + Left;
                if ((dx * dx) + (dy * dy) <= 1f && (value == Under || mask[at] != Empty))
                {
                    mask[at] = value;
                }
            }
        }
    }

    private static byte At(ReadOnlySpan<byte> mask, int column, int row) =>
        column >= -Left && column < Left && row >= -Top && row < Rows - Top ? mask[((row + Top) * Columns) + column + Left] : Empty;

    // Rim where the cloud meets the air, the light of the crest the soles stand in, and else what the lumps painted. A
    // cloud still in scraps has no rim yet: rimmed, they read as bubbles.
    private static ColorRgba ToneOf(ReadOnlySpan<byte> mask, int column, int row, bool crest, bool scraps)
    {
        CloudTones tones = FlightCloudLook.Tones;
        if (scraps)
        {
            return At(mask, column, row + 1) == Empty ? tones.Under : tones.Body;
        }

        if (At(mask, column - 1, row) == Empty || At(mask, column + 1, row) == Empty || At(mask, column, row + 1) == Empty)
        {
            return FlightCloudLook.Rim;
        }

        if (At(mask, column, row - 1) == Empty)
        {
            return row < 1 && column < 4 ? tones.Under : FlightCloudLook.Rim;
        }

        return crest
            ? tones.Lit
            : At(mask, column, row) switch
            {
                Under => tones.Under,
                Lit => tones.Lit,
                _ => tones.Body,
            };
    }

    private void Draw(GeometryBatch batch, in CloudScene scene, bool front)
    {
        Span<byte> mask = stackalloc byte[Columns * Rows];
        mask.Clear();
        Mask(in scene, mask);
        GeometryCellCanvas canvas = this.CanvasOn(batch, scene.Soles);
        canvas.Opacity = Math.Clamp(scene.Presence * (scene.Still ? 1f : 1.7f), 0f, 1f);
        for (int row = -Top; row < Rows - Top; row++)
        {
            int from = -Left;
            ColorRgba run = default;
            for (int column = -Left; column <= Left; column++)
            {
                int lip = LipRow(column);
                ColorRgba tone = At(mask, column, row) != Empty && (!scene.Attached || (row >= lip) == front)
                    ? ToneOf(mask, column, row, scene.Attached && row == lip, !scene.Still && scene.Presence < FlightCloudLook.ScrapsBelow)
                    : default;
                if (tone != run)
                {
                    if (run.A > 0)
                    {
                        canvas.Span(from, column, row, run);
                    }

                    (from, run) = (column, tone);
                }
            }
        }
    }

    private void DrawWisps(GeometryBatch batch, in CloudScene scene)
    {
        WispTrail trail = scene.Wisps;
        for (int i = 0; i < trail.Count; i++)
        {
            Wisp wisp = trail[i];
            float age = (scene.Time - wisp.Born) / FlightCloudLook.WispSeconds;
            if (age is < 0f or >= 1f)
            {
                continue;
            }

            GeometryCellCanvas canvas = this.CanvasOn(batch, wisp.At);
            canvas.Opacity = (1f - age) * 0.9f * scene.Presence;
            if (age < 0.4f)
            {
                canvas.Span(-1, 2, -2, FlightCloudLook.Tones.Lit);
                canvas.Span(-3, 3, -1, FlightCloudLook.Tones.Lit);
                canvas.Span(-4, 4, 0, FlightCloudLook.Tones.Body);
                canvas.Span(-3, 2, 1, FlightCloudLook.Tones.Under);
            }
            else
            {
                canvas.Span(-1, 1, -1, FlightCloudLook.Tones.Lit);
                canvas.Span(-2, 3, 0, FlightCloudLook.Tones.Body);
                canvas.Span(-1, 1, 1, FlightCloudLook.Tones.Under);
            }
        }
    }

    // The canvas on the art pixel grid, its cell (0, 0) at the art pixel nearest the point.
    private GeometryCellCanvas CanvasOn(GeometryBatch batch, Vector2 at)
    {
        if (!ReferenceEquals(_batch, batch))
        {
            (_batch, _canvas) = (batch, new GeometryCellCanvas(batch));
        }

        GeometryCellCanvas canvas = _canvas!;
        float pixel = WildPixels.Of(batch);
        canvas.CellSize = pixel;
        canvas.Origin = WildPixels.Snap(at, pixel);
        return canvas;
    }
}
