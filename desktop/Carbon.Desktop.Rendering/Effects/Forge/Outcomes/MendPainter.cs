// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Effects.Forge.Sculpting;

namespace Carbon.Desktop.Rendering.Effects.Forge.Outcomes;

/// <summary>Repair: short blows close the cuts one pair at a time; done is one cool glint, a refusal a dull puff.</summary>
internal static class MendPainter
{
    private const float Period = SmithTimeline<bool>.BlowPeriod;

    /// <summary>Cuts still open while the hammer works: each blow closes two, the answer closes the rest.</summary>
    public static int OpenWhileWorking(float time) => Math.Max(2, Scratches.Count - (2 * (int)(time / Period)));

    public static void PaintWork(in SmithScene scene, Scratches scratches) =>
        scene.PaintItem(new MendShade(scratches, OpenWhileWorking(scene.Time), 0f));

    public static void PaintWorkSparks(in SmithScene scene)
    {
        int blows = (int)(scene.Time / Period);
        if (blows > 0)
        {
            SparkPainter.Paint(in scene, scene.Time - (blows * Period), (blows * 23) + 5, 6, 0.65f, ForgePalette.FireHot, ForgePalette.Ember);
        }
    }

    public static void PaintResult(in SmithScene scene, Scratches scratches, bool mended)
    {
        float glint = mended ? SmithMath.Share(scene.Time, 0.14f, 0.72f) : 0f;
        scene.PaintItem(new MendShade(scratches, mended ? 0 : Scratches.Count, glint));
    }

    public static void PaintResultOver(in SmithScene scene, bool mended)
    {
        if (!mended)
        {
            SparkPainter.Paint(in scene, scene.Time, 505, 5, 0.5f, ForgePalette.DullSpark, ForgePalette.Smoke);
            SmokePainter.Paint(in scene, SmithAnchors.CentreColumn - 10, scene.At.ContactRow, scene.Time - 0.08f, 0.9f, 0.8f);
            return;
        }

        SparkPainter.Paint(in scene, scene.Time, 606, 8, 0.8f, ForgePalette.Glint, ForgePalette.GlintCool);

        // The glint leaves the tip as a small star.
        float share = SmithMath.Share(scene.Time, 0.66f, 1.05f);
        if (share is > 0f and < 1f)
        {
            int column = scene.At.ItemColumn + scene.Item.Right - 2;
            int row = scene.At.ItemRow + scene.Item.Top + 1;
            int arm = scene.Style.ReduceMotion ? 2 : 1 + (int)(3f * MathF.Sin(share * MathF.PI));
            StageCanvas canvas = scene.Canvas;
            canvas.Fill(column - arm, row, (arm * 2) + 1, 1, ForgePalette.GlintCool);
            canvas.Fill(column, row - arm, 1, (arm * 2) + 1, ForgePalette.GlintCool);
            canvas.Fill(column - 1, row, 3, 1, ForgePalette.Glint);
            canvas.Fill(column, row - 1, 1, 3, ForgePalette.Glint);
        }
    }
}
