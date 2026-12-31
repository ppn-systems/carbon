// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Social.Mail;

/// <summary>
/// A letter drawn in square cells: sealed with wax or open with its flap up and its sheet showing, with a small parcel when
/// something is in it. Sealed and open differ in shape, so a letter is told apart without colour.
/// </summary>
internal static class EnvelopeGlyph
{
    private const int Across = 14;
    private const int Down = 10;
    private const int FlapRows = 5;

    private static readonly ColorRgba s_paper = new(214, 190, 142, 255);
    private static readonly ColorRgba s_paperLight = new(236, 216, 174, 255);
    private static readonly ColorRgba s_fold = new(140, 112, 76, 255);
    private static readonly ColorRgba s_inside = new(96, 74, 50, 255);
    private static readonly ColorRgba s_sheet = new(244, 238, 220, 255);
    private static readonly ColorRgba s_wax = new(176, 44, 40, 255);
    private static readonly ColorRgba s_box = new(150, 98, 54, 255);
    private static readonly ColorRgba s_ribbon = new(228, 176, 72, 255);

    /// <summary>Draws a letter <paramref name="width"/> across, its body centred on <paramref name="center"/>.</summary>
    /// <param name="batch">The geometry pass.</param>
    /// <param name="center">The middle of the closed letter.</param>
    /// <param name="width">How far across it is; a whole multiple of 14 keeps the cells whole.</param>
    /// <param name="flap">0 sealed; 1 open with the flap fully up; between, the flap on its way.</param>
    /// <param name="parcel">Whether something is in it.</param>
    /// <param name="opacity">How much of it is seen.</param>
    public static void Draw(GeometryBatch batch, Vector2 center, float width, float flap, bool parcel, float opacity = 1f)
    {
        ArgumentNullException.ThrowIfNull(batch);
        float cell = MathF.Max(1f, MathF.Floor(width / Across));
        float left = MathF.Floor(center.X - (Across * cell * 0.5f));
        float top = MathF.Floor(center.Y - (Down * cell * 0.5f));
        bool open = flap > 0f;
        if (open)
        {
            int rows = Math.Max(1, (int)MathF.Round(FlapRows * flap));
            for (int row = 0; row < rows; row++)
            {
                // The raised flap: a point above the body, widening down to it.
                float inset = (rows - row) * ((Across * 0.5f) - 1f) / rows;
                float x = left + (MathF.Floor(inset) * cell);
                float y = top - ((rows - row) * cell);
                float span = (Across * cell) - (2f * (x - left));
                Cells(batch, x, y, span, cell, s_fold, opacity);
                if (span > 2f * cell)
                {
                    Cells(batch, x + cell, y, span - (2f * cell), cell, s_inside, opacity);
                }
            }

            Cells(batch, left + (3f * cell), top - cell, (Across - 6) * cell, 2f * cell, s_sheet, opacity);
        }

        Cells(batch, left, top, Across * cell, Down * cell, s_paper, opacity);
        Cells(batch, left, top, Across * cell, cell, open ? s_inside : s_paperLight, opacity);
        Cells(batch, left, top + ((Down - 1) * cell), Across * cell, cell, s_fold, opacity);
        for (int step = 0; step < Across / 2; step++)
        {
            // Sealed, the flap's edges run down to the seal; open, the pocket's edges run up from the foot.
            int row = open ? Down - 2 - step : 1 + (step * 5 / (Across / 2));
            Cells(batch, left + (step * cell), top + (row * cell), cell, cell, s_fold, opacity);
            Cells(batch, left + ((Across - 1 - step) * cell), top + (row * cell), cell, cell, s_fold, opacity);
        }

        if (!open)
        {
            Cells(batch, left + (5f * cell), top + (4f * cell), 4f * cell, 3f * cell, s_wax, opacity);
            Cells(batch, left + (6f * cell), top + (3f * cell), 2f * cell, 5f * cell, s_wax, opacity);
        }

        if (parcel)
        {
            float x = left + ((Across - 4) * cell);
            float y = top + ((Down - 3) * cell);
            Cells(batch, x, y, 5f * cell, 4f * cell, s_box, opacity);
            Cells(batch, x + (2f * cell), y, cell, 4f * cell, s_ribbon, opacity);
            Cells(batch, x, y + cell, 5f * cell, cell, s_ribbon, opacity);
        }
    }

    private static void Cells(GeometryBatch batch, float x, float y, float width, float height, ColorRgba color, float opacity) =>
        batch.FillRectangle(new RectangleF(x, y, width, height), color.WithAlpha((byte)(color.A * opacity)));
}
