// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Menu.Backdrop.Camp;

/// <summary>Fireflies in groups over the grass: single cells with a soft step of light around them.</summary>
internal sealed class Fireflies : IScenePart
{
    private const int PerGroup = 5;
    private static readonly ColorRgba s_body = new(226, 246, 140, 255);
    private static readonly ColorRgba s_glow = new(190, 232, 110, 255);
    private static readonly (float X, float Y)[] s_groups = [(0.045f, 0.73f), (0.295f, 0.87f), (0.665f, 0.86f), (0.965f, 0.75f)];

    public void Draw(ICellCanvas canvas, SceneLayout layout, in SceneMoment moment)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(layout);
        for (int g = 0; g < s_groups.Length; g++)
        {
            (float gx, float gy) = s_groups[g];
            for (int i = 0; i < PerGroup; i++)
            {
                int seed = (g * 16) + i;
                float t = moment.Time * (0.25f + (CellHash.Value(seed, 121) * 0.3f));
                float phase = CellHash.Value(seed, 122) * MathF.Tau;
                int x = layout.X(gx) + CellHash.Range(seed, 123, -18, 18) + (int)MathF.Round(MathF.Sin(t + phase) * 6f);
                int y = layout.Y(gy) + CellHash.Range(seed, 124, -12, 12) + (int)MathF.Round(MathF.Cos((t * 1.4f) + phase) * 4f);
                float lit = MathF.Max(0f, MathF.Sin((moment.Time * (0.9f + CellHash.Value(seed, 125))) + phase));
                if (lit <= 0.05f)
                {
                    continue;
                }

                ColorRgba glow = s_glow.WithAlphaFactor(0.16f * lit);
                canvas.Fill(x - 1, y - 1, 3, 3, glow);
                canvas.Fill(x - 2, y, 5, 1, glow);
                canvas.Fill(x, y - 2, 1, 5, glow);
                canvas.Dot(x, y, s_body.WithAlphaFactor(lit));
            }
        }
    }
}
