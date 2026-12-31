// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Forge.Outcomes;

/// <summary>Sparks as single cells: white-hot as they leave, then orange, then gone.</summary>
internal static class SparkPainter
{
    public static void Paint(in SmithScene scene, float age, int seed, int count, float speed, ColorRgba hot, ColorRgba cool)
    {
        int sparks = scene.Style.Sparks(count);
        int column = SmithAnchors.ImpactColumn;
        int row = scene.At.ContactRow;
        for (int i = 0; i < sparks; i++)
        {
            if (!SparkBurst.TryLocate(i, seed, age, speed, SmithAnchors.AnvilTop - 1 - row, out int x, out int y, out float left))
            {
                continue;
            }

            ColorRgba color = left > 0.6f ? hot : cool;
            scene.Canvas.Dot(column + x, row + y, color);

            // A young spark drags one cell of its tail behind it.
            if (left > 0.75f && SparkBurst.TryLocate(i, seed, age - 0.02f, speed, SmithAnchors.AnvilTop - 1 - row, out int fromX, out int fromY, out _))
            {
                scene.Canvas.Dot(column + fromX, row + fromY, SmithMath.Fade(cool, 0.6f));
            }
        }
    }
}
