// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Effects.Forge.Sculpting;

namespace Carbon.Desktop.Rendering.Effects.Forge.Outcomes;

/// <summary>One puff of grey smoke: a cluster of round blocks that rises, swells and thins.</summary>
internal static class SmokePainter
{
    public static void Paint(in SmithScene scene, int column, int row, float age, float life, float size)
    {
        if (age < 0f || age >= life)
        {
            return;
        }

        float share = age / life;
        float grown = SmithMath.EaseOut(share);
        int rise = scene.Style.ReduceMotion ? 0 : (int)MathF.Round(16f * grown);
        float alpha = share < 0.4f ? 0.85f : 0.85f * (1f - ((share - 0.4f) / 0.6f));
        int radius = (int)MathF.Round((2f + (3f * grown)) * size);
        int spread = scene.Style.ReduceMotion ? 3 : (int)MathF.Round(3f + (4f * grown));
        StageCanvas canvas = scene.Canvas;
        canvas.Disk(column - spread, row - rise + 2, radius, radius - 1, SmithMath.Fade(ForgePalette.Smoke, alpha * 0.7f));
        canvas.Disk(column + spread, row - rise, radius - 1, radius - 1, SmithMath.Fade(ForgePalette.Smoke, alpha * 0.8f));
        canvas.Disk(column, row - rise - 3, radius + 1, radius, SmithMath.Fade(ForgePalette.Smoke, alpha));
        canvas.Disk(column - 1, row - rise - 4, radius - 1, radius - 2, SmithMath.Fade(ForgePalette.SmokeLight, alpha));
    }
}
