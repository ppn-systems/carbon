// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Effects.Forge.Sculpting;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Forge.Outcomes;

/// <summary>Success: the heat bursts into a ring of cells, the item rises and turns to its new sheen, gold rains a moment.</summary>
internal static class SuccessPainter
{
    /// <summary>Cells the item rises.</summary>
    public const int Rise = 4;

    /// <summary>Seconds into the outcome when the item starts to turn to its new level.</summary>
    public const float TurnsAt = 0.24f;

    private const int Drops = 18;

    public static void Paint(in SmithScene scene, ItemCells turned)
    {
        float time = scene.Time;
        int rise = scene.Style.ReduceMotion ? 0 : (int)MathF.Round(Rise * SmithMath.EaseOut(SmithMath.Share(time, 0.08f, 0.45f)));
        float heat = 1f - SmithMath.Share(time, 0.45f, 0.75f);
        ChargePainter.PaintGlow(in scene, heat);
        PaintRing(in scene, rise);
        scene.PaintItem(new SheenTurnShade(turned, SmithMath.Share(time, TurnsAt, 0.7f), heat), rise);
    }

    public static void PaintRain(in SmithScene scene)
    {
        if (scene.Style.IsLow || scene.Style.ReduceMotion)
        {
            return;
        }

        for (int i = 0; i < Drops; i++)
        {
            float age = scene.Time - 0.22f - (0.6f * SmithMath.Hash(i + 40));
            if (age < 0f)
            {
                continue;
            }

            int column = SmithAnchors.CentreColumn - 24 + (int)(48f * SmithMath.Hash(i + 60));
            int start = 4 + (int)(16f * SmithMath.Hash(i + 80));
            int floor = column is >= SmithAnchors.CentreColumn - 11 and <= SmithAnchors.CentreColumn + 18 ? SmithAnchors.AnvilTop - 1 : SmithAnchors.Floor;
            int row = start + (int)(age * (30f + (24f * SmithMath.Hash(i + 100))));
            float fade = 1f - SmithMath.Share(scene.Time, 1.2f, 1.55f);
            int size = i % 5 == 0 ? 2 : 1;
            if (row >= floor)
            {
                // A landed drop glints out where it fell.
                row = floor;
                fade *= 1f - SmithMath.Share(age, 0.5f, 1.0f);
                size = 1;
            }
            else
            {
                scene.Canvas.Dot(column, row - 1, SmithMath.Fade(ForgePalette.Gold, fade * 0.45f));
            }

            scene.Canvas.Fill(column, row - (size - 1), size, size, SmithMath.Fade(i % 3 == 0 ? ForgePalette.GoldPale : ForgePalette.Gold, fade));
        }
    }

    private static void PaintRing(in SmithScene scene, int rise)
    {
        float share = SmithMath.Share(scene.Time, 0f, 0.55f);
        if (!scene.Style.Bursts || scene.Style.ReduceMotion || share >= 1f)
        {
            return;
        }

        float grown = SmithMath.EaseOut(share);
        int column = SmithAnchors.CentreColumn;
        int row = scene.At.CentreRow - rise;
        StageCanvas canvas = scene.Canvas;
        ColorRgba outer = SmithMath.Fade(ForgePalette.Gold, 1f - share);
        ColorRgba inner = SmithMath.Fade(ForgePalette.GoldPale, 1f - share);
        int radius = 8 + (int)(26f * grown);
        canvas.Disk(column, row, radius, radius * 2 / 3, SmithMath.Fade(ForgePalette.Gold.WithAlpha(46), 1f - share));
        canvas.Ring(column, row, radius, inner, share < 0.4f ? 1 : 2);
        canvas.Ring(column, row, radius + 1, outer, share < 0.25f ? 1 : 3);
        canvas.Ring(column, row, radius * 2 / 3, outer, 5);
    }
}
