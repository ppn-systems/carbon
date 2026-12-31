// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Effects.Forge.Outcomes;

/// <summary>No change: the item cools back to its colour and lets out one puff of smoke.</summary>
internal static class NoChangePainter
{
    public static void Paint(in SmithScene scene)
    {
        float heat = 0.8f * (1f - SmithMath.Share(scene.Time, 0.08f, 0.8f));
        ChargePainter.PaintGlow(in scene, heat);
        scene.PaintItem(new HeatShade(heat));
    }

    public static void PaintOver(in SmithScene scene)
    {
        SparkPainter.Paint(in scene, scene.Time, 202, 6, 0.55f, ForgePalette.DullSpark, ForgePalette.Smoke);
        SmokePainter.Paint(in scene, SmithAnchors.CentreColumn - 10, scene.At.ContactRow, scene.Time - 0.08f, 1.15f, 1f);
    }
}
