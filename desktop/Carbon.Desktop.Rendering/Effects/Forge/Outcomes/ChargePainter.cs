// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Effects.Forge.Sculpting;

namespace Carbon.Desktop.Rendering.Effects.Forge.Outcomes;

/// <summary>The charge: blows that fall in a rhythm, each brighter, the item cooling a little between them.</summary>
internal static class ChargePainter
{
    /// <summary>The heat after the blows that have fallen.</summary>
    public static float HeatAt(float time, SmithRhythm rhythm)
    {
        int blows = (int)(time / rhythm.Period);
        if (blows <= 0)
        {
            return 0.12f * (time / rhythm.Period);
        }

        float share = blows / (float)rhythm.Blows;
        float level = share >= 1f ? 1f : share > 0.5f ? 0.7f : 0.42f;
        float since = time % rhythm.Period / rhythm.Period;
        return level * (1f - (0.18f * since));
    }

    public static void Paint(in SmithScene scene, SmithRhythm rhythm)
    {
        float heat = HeatAt(scene.Time, rhythm);
        PaintGlow(in scene, heat);
        scene.PaintItem(new HeatShade(heat));
    }

    public static void PaintSparks(in SmithScene scene, SmithRhythm rhythm)
    {
        int blows = (int)(scene.Time / rhythm.Period);
        if (blows > 0)
        {
            SparkPainter.Paint(
                in scene, scene.Time - (blows * rhythm.Period), blows * 17, 7 + (Math.Min(blows, 3) * 3), 0.85f + (0.1f * Math.Min(blows, 3)), ForgePalette.FireCore, ForgePalette.Fire);
        }
    }

    /// <summary>The warm light the hot metal throws around the anvil.</summary>
    public static void PaintGlow(in SmithScene scene, float heat)
    {
        if (heat <= 0.05f)
        {
            return;
        }

        float strength = heat * scene.Style.Light;
        StageCanvas canvas = scene.Canvas;
        canvas.Disk(SmithAnchors.CentreColumn, scene.At.CentreRow, 23, 14, SmithMath.Fade(ForgePalette.Fire.WithAlpha(22), strength));
        canvas.Disk(SmithAnchors.CentreColumn, scene.At.CentreRow, 16, 9, SmithMath.Fade(ForgePalette.Fire.WithAlpha(30), strength));
    }
}
