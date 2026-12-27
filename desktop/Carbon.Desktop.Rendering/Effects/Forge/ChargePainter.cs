// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Forge;

namespace Carbon.Desktop.Rendering.Effects.Forge;

/// <summary>The charge: three blows, each brighter, the item cooling a little between them.</summary>
internal static class ChargePainter
{
    private const float Period = SmithTimeline<EnhancementOutcome>.BlowPeriod;

    /// <summary>The heat after the blows that have fallen.</summary>
    public static float HeatAt(float time)
    {
        int blows = (int)(time / Period);
        if (blows <= 0)
        {
            return 0.12f * (time / Period);
        }

        float level = blows == 1 ? 0.42f : blows == 2 ? 0.7f : 1f;
        float since = time % Period / Period;
        return level * (1f - (0.18f * since));
    }

    public static void Paint(in SmithScene scene)
    {
        float heat = HeatAt(scene.Time);
        PaintGlow(in scene, heat);
        scene.PaintItem(new HeatShade(heat));
    }

    public static void PaintSparks(in SmithScene scene)
    {
        int blows = (int)(scene.Time / Period);
        if (blows > 0)
        {
            SparkPainter.Paint(
                in scene, scene.Time - (blows * Period), blows * 17, 7 + (Math.Min(blows, 3) * 3), 0.85f + (0.1f * Math.Min(blows, 3)), ForgePalette.FireCore, ForgePalette.Fire);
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
