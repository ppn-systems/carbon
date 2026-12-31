// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Effects.Forge.Sculpting;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Forge;

/// <summary>
/// The place the work is done: the dark back wall of a smithy, the forge on the left and its one warm light, and the
/// stone floor. Calm everywhere but at the fire (docs/art/look.md rules 5 and 7).
/// </summary>
internal static class SmithyBackdrop
{
    private const int BrickWidth = 13;
    private const int BrickHeight = 6;
    private const int FloorRow = 60;
    private const int HearthMouthColumn = 10;
    private const int HearthMouthRow = 46;

    /// <summary>Paints the place; <paramref name="light"/> is the colour the forge's light takes.</summary>
    public static void Paint(in StageCanvas canvas, ColorRgba light, float time, in StageStyle style)
    {
        float flicker = style.IsLow || style.ReduceMotion ? 0f : time;
        PaintWall(in canvas);
        PaintFloor(in canvas);
        PaintLight(in canvas, light, style.Light * (1f + (style.ReduceFlashes || flicker == 0f ? 0f : 0.1f * MathF.Sin(time * 9f) * MathF.Sin(time * 5.3f))));
        PaintHearth(in canvas, flicker);

        // The stump's shadow on the floor, away from the fire.
        canvas.Disk(SmithAnchors.CentreColumn + 3, SmithAnchors.Floor + 1, 17, 2, ForgePalette.Shadow.WithAlpha(170));
    }

    private static void PaintWall(in StageCanvas canvas)
    {
        canvas.Fill(0, 0, canvas.Columns, FloorRow, ForgePalette.Mortar);
        for (int course = 0; course * BrickHeight < FloorRow; course++)
        {
            int shift = (course & 1) * (BrickWidth / 2);
            for (int brick = -1; (brick * BrickWidth) + shift < canvas.Columns; brick++)
            {
                float tone = SmithMath.Hash((course * 31) + brick + 7);
                ColorRgba color = tone < 0.16f ? ForgePalette.BrickLight : tone > 0.72f ? ForgePalette.BrickDark : ForgePalette.Brick;
                canvas.Fill((brick * BrickWidth) + shift, course * BrickHeight, BrickWidth - 1, BrickHeight - 1, color);
            }
        }

        // The wall falls into shade under the roof.
        canvas.Fill(0, 0, canvas.Columns, 4, ForgePalette.Shadow.WithAlpha(150));
        canvas.Fill(0, 4, canvas.Columns, 6, ForgePalette.Shadow.WithAlpha(80));
    }

    private static void PaintFloor(in StageCanvas canvas)
    {
        canvas.Fill(0, FloorRow, canvas.Columns, canvas.Rows - FloorRow, ForgePalette.Floor);
        canvas.Fill(0, FloorRow, canvas.Columns, 1, ForgePalette.FloorEdge);
        canvas.Fill(0, FloorRow + 6, canvas.Columns, 1, ForgePalette.FloorSeam);
        for (int slab = 0; slab < 5; slab++)
        {
            canvas.Fill(8 + (slab * 17), FloorRow + 1, 1, 5, ForgePalette.FloorSeam);
            canvas.Fill((slab * 19) - 2, FloorRow + 7, 1, canvas.Rows - FloorRow - 7, ForgePalette.FloorSeam);
        }
    }

    private static void PaintLight(in StageCanvas canvas, ColorRgba light, float strength)
    {
        canvas.Disk(HearthMouthColumn, HearthMouthRow, 52, 38, SmithMath.Fade(light.WithAlpha(12), strength));
        canvas.Disk(HearthMouthColumn, HearthMouthRow, 36, 27, SmithMath.Fade(light.WithAlpha(16), strength));
        canvas.Disk(HearthMouthColumn, HearthMouthRow, 22, 18, SmithMath.Fade(light.WithAlpha(22), strength));
    }

    private static void PaintHearth(in StageCanvas canvas, float time)
    {
        // Hood, stone surround with the light of its own fire on its right, and the arched mouth.
        for (int row = 0; row < 12; row++)
        {
            int width = 12 + (row * 2 / 3);
            canvas.Fill(0, 18 + row, width, 1, ForgePalette.StoneDark);
            canvas.Dot(width, 18 + row, ForgePalette.Ink);
        }

        canvas.Fill(0, 29, 22, 2, ForgePalette.Stone);
        canvas.Fill(0, 29, 22, 1, ForgePalette.StoneLight);
        canvas.Fill(0, 31, 21, 29, ForgePalette.StoneDark);
        canvas.Fill(17, 31, 4, 29, ForgePalette.Stone);
        canvas.Fill(21, 29, 1, 31, ForgePalette.Ink);
        for (int course = 0; course < 4; course++)
        {
            canvas.Fill(0, 37 + (course * 7), 21, 1, ForgePalette.Ink.WithAlpha(120));
        }

        canvas.Fill(5, 35, 10, 2, ForgePalette.Soot);
        canvas.Fill(3, 37, 14, 17, ForgePalette.Soot);
        canvas.Fill(4, 36, 12, 1, ForgePalette.Soot);

        ReadOnlySpan<byte> tongues = [3, 6, 9, 7, 10, 13, 11, 7, 9, 6, 4, 2];
        for (int i = 0; i < tongues.Length; i++)
        {
            float wave = time == 0f ? 0f : MathF.Sin((time * 9f) + (i * 1.9f));
            int height = tongues[i] + (int)MathF.Round(wave * 1.4f);
            int column = 4 + i;
            canvas.Fill(column, 52 - height, 1, height, ForgePalette.Ember);
            canvas.Fill(column, 52 - (height * 2 / 3), 1, height * 2 / 3, ForgePalette.Fire);
            canvas.Fill(column, 52 - (height / 3), 1, height / 3, ForgePalette.FireHot);
        }

        for (int coal = 0; coal < 14; coal++)
        {
            float tone = SmithMath.Hash(coal + 90);
            canvas.Fill(3 + coal, 51 + (coal % 3 == 1 ? 1 : 0), 1, 3, tone > 0.66f ? ForgePalette.FireHot : tone > 0.3f ? ForgePalette.Ember : ForgePalette.EmberDeep);
        }

        canvas.Fill(3, 54, 14, 1, ForgePalette.Ink);
    }
}
