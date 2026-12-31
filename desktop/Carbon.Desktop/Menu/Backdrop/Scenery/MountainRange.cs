// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Menu.Backdrop.Scenery;

/// <summary>A range of broken, unequal peaks. The far one carries snow lit from the moon's side; the near one is darker.</summary>
internal sealed class MountainRange : IScenePainting
{
    private static readonly ColorRgba s_crest = new(186, 198, 232, 255);
    private readonly Peak[] _peaks;
    private readonly Look _look;
    private readonly int _seed;

    private MountainRange(Peak[] peaks, Look look, int seed)
    {
        _peaks = peaks;
        _look = look;
        _seed = seed;
    }

    /// <summary>Gets the far range with the snow caps, its valley behind the title.</summary>
    public static MountainRange Far { get; } = new(
        [
            new(-0.02f, 0.25f, 0.13f), new(0.085f, 0.37f, 0.10f), new(0.17f, 0.30f, 0.10f), new(0.215f, 0.22f, 0.08f),
            new(0.36f, 0.13f, 0.12f), new(0.50f, 0.085f, 0.13f), new(0.63f, 0.14f, 0.11f), new(0.785f, 0.23f, 0.08f),
            new(0.81f, 0.34f, 0.12f), new(0.915f, 0.29f, 0.09f), new(1.02f, 0.36f, 0.12f),
        ],
        new Look(new(30, 42, 76, 255), new(37, 52, 90, 255), new(22, 32, 62, 255), new(132, 150, 196, 255), new(74, 92, 142, 255)),
        3);

    /// <summary>Gets the nearer, darker range.</summary>
    public static MountainRange Near { get; } = new(
        [
            new(0.00f, 0.19f, 0.11f), new(0.12f, 0.12f, 0.09f), new(0.235f, 0.165f, 0.10f), new(0.34f, 0.07f, 0.11f),
            new(0.47f, 0.045f, 0.10f), new(0.585f, 0.075f, 0.09f), new(0.70f, 0.10f, 0.09f), new(0.775f, 0.17f, 0.08f),
            new(0.88f, 0.125f, 0.10f), new(1.00f, 0.215f, 0.10f),
        ],
        new Look(new(19, 27, 52, 255), new(27, 37, 68, 255), new(14, 21, 42, 255), default, default),
        7);

    public void Paint(ICellCanvas canvas, SceneLayout layout)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(layout);
        int horizon = layout.Horizon;
        for (int x = layout.Left; x < layout.Right; x++)
        {
            int height = this.HeightAt(layout, x, out int owner);
            int top = horizon - height;
            Peak peak = _peaks[owner];
            float fromPeak = x - (peak.X * layout.Columns);

            // The moon is on the right: the right flank of a peak is lit. A ridge runs down from the summit and bends.
            float ridge = (MathF.Sin(height * 0.16f) * 3f) + (MathF.Sin((height * 0.47f) + owner) * 1.5f);
            canvas.Fill(x, top, 1, height, _look.Body);
            int crease = top + (int)(MathF.Abs(fromPeak) * 1.15f) + (int)ridge;
            if (fromPeak > 0f)
            {
                canvas.Fill(x, top, 1, Math.Min(height, Math.Max(2, crease - top)), _look.Lit);
            }
            else
            {
                canvas.Fill(x, top, 1, Math.Min(height, Math.Max(1, crease - top)), _look.Shade);
            }

            // Short gullies below the ridge break the flat faces.
            if (CellHash.Value(x / 2, _seed + 40) > 0.72f && height > 14)
            {
                int gully = top + CellHash.Range(x / 2, _seed + 41, 5, height / 2);
                canvas.Fill(x, gully, 1, CellHash.Range(x, _seed + 42, 3, 8), _look.Shade);
            }

            if (_look.Snow.A == 0 || peak.Tall < 0.2f)
            {
                continue;
            }

            int summit = horizon - (int)(peak.Tall * layout.Rows);
            int hem = (int)(Triangle(x + owner, 11) * 7f) + CellHash.Range(x / 2, _seed, -2, 3);
            int line = summit + (int)(layout.Rows * 0.062f) + hem;
            if (top < line)
            {
                int below = top - summit;
                float edge = (below * 0.3f) + (MathF.Sin(below * 0.4f) * 1.6f);
                bool lit = fromPeak > -edge;
                canvas.Fill(x, top, 1, line - top, lit ? _look.Snow : _look.SnowShade);

                // The moon catches the very crest.
                if (lit && fromPeak > 1f)
                {
                    canvas.Dot(x, top, s_crest);
                }
            }
        }
    }

    /// <summary>Returns how many rows the range rises above the horizon in a column.</summary>
    public int HeightAt(SceneLayout layout, int x, out int owner)
    {
        float best = 0f;
        owner = 0;
        for (int i = 0; i < _peaks.Length; i++)
        {
            Peak p = _peaks[i];
            float run = MathF.Abs((x / (float)layout.Columns) - p.X) / p.Half;
            float h = p.Tall * (1f - (run * 0.72f)) * layout.Rows;
            if (run < 1.35f && h > best)
            {
                best = h;
                owner = i;
            }
        }

        // Broken rock: two saw-toothed steps of unequal width.
        float broken = (Triangle(x, 17 + _seed) * 3.4f) + (Triangle(x + 5, 6) * 1.4f) + (CellHash.Value(x / 2, _seed) * 1.2f);
        return Math.Max(4, (int)(best + broken - 2f));
    }

    private static float Triangle(int x, int period) => MathF.Abs((((x % period) + period) % period / (float)period) - 0.5f) * 2f;

    private readonly record struct Peak(float X, float Tall, float Half);

    private readonly record struct Look(ColorRgba Body, ColorRgba Lit, ColorRgba Shade, ColorRgba Snow, ColorRgba SnowShade);
}
