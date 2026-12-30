// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Effects.Forge.Sculpting;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Forge.Outcomes;

/// <summary>
/// One level down: a crack runs through the item in three steps and glows, then closes, and the item has lost its old
/// sheen. The stage darkens at its edge.
/// </summary>
internal static class DowngradePainter
{
    /// <summary>Seconds into the outcome when the item has turned to its lower level.</summary>
    public const float TurnsAt = 0.95f;

    private const float CloseFrom = 0.75f;
    private const float Closed = 1.15f;

    /// <summary>The thirds of the crack open at <paramref name="time"/>.</summary>
    public static int StepsAt(float time) => time < 0.06f ? 0 : time < 0.16f ? 1 : time < 0.26f ? 2 : 3;

    public static void Paint(in SmithScene scene, CrackPath crack, ItemCells lost)
    {
        float closed = SmithMath.Share(scene.Time, CloseFrom, Closed);
        float heat = 0.7f * (1f - SmithMath.Share(scene.Time, 0.08f, 0.45f));
        ChargePainter.PaintGlow(in scene, heat);
        SmithScene shown = scene.Time < TurnsAt ? scene : scene with { Item = lost };
        shown.PaintItem(new CrackShade(crack, closed >= 1f ? 0 : StepsAt(scene.Time), closed, heat));
    }

    public static void PaintOver(in SmithScene scene)
    {
        SparkPainter.Paint(in scene, scene.Time, 303, 8, 0.8f, ForgePalette.Fire, ForgePalette.EmberDeep);
        float dark = SmithMath.Share(scene.Time, 0f, 0.2f) * (1f - SmithMath.Share(scene.Time, 1.15f, 1.6f));
        StageCanvas canvas = scene.Canvas;
        for (int band = 0; band < 4; band++)
        {
            int inset = band * 3;
            ColorRgba color = SmithMath.Fade(ForgePalette.Shadow.WithAlpha((byte)(190 - (band * 45))), dark);
            canvas.Fill(inset, inset, canvas.Columns - (inset * 2), 3, color);
            canvas.Fill(inset, canvas.Rows - inset - 3, canvas.Columns - (inset * 2), 3, color);
            canvas.Fill(inset, inset + 3, 3, canvas.Rows - (inset * 2) - 6, color);
            canvas.Fill(canvas.Columns - inset - 3, inset + 3, 3, canvas.Rows - (inset * 2) - 6, color);
        }
    }
}
