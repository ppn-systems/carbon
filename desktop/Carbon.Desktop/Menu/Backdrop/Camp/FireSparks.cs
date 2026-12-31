// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Menu.Backdrop.Camp;

/// <summary>Sparks that rise from the campfire and die.</summary>
internal sealed class FireSparks : IScenePart
{
    private const int Sparks = 12;
    private static readonly ColorRgba s_hot = new(255, 224, 130, 255);
    private static readonly ColorRgba s_cooling = new(255, 138, 52, 255);

    public void Draw(ICellCanvas canvas, SceneLayout layout, in SceneMoment moment)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(layout);
        for (int i = 0; i < Sparks; i++)
        {
            float speed = 0.3f + (CellHash.Value(i, 111) * 0.35f);
            float age = ((moment.Time * speed) + CellHash.Value(i, 112)) % 1f;
            int x = layout.FireX + CellHash.Range(i, 113, -4, 4) + (int)MathF.Round(MathF.Sin((age * 8f) + i) * 3f * age);
            int y = layout.Ground - 12 - (int)(age * (22f + (CellHash.Value(i, 114) * 26f)));
            ColorRgba color = (age < 0.4f ? s_hot : s_cooling).WithAlphaFactor(1f - age);
            canvas.Dot(x, y, color);
        }
    }
}
