// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Menu.Backdrop.Camp;

/// <summary>Puffs of smoke that rise from the chimney, grow and thin.</summary>
internal sealed class ChimneySmoke : IScenePart
{
    private const int Puffs = 7;
    private static readonly ColorRgba s_smoke = new(126, 140, 178, 255);

    public void Draw(ICellCanvas canvas, SceneLayout layout, in SceneMoment moment)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(layout);
        for (int i = 0; i < Puffs; i++)
        {
            float age = ((moment.Time * 0.11f) + (i / (float)Puffs)) % 1f;
            int x = layout.ChimneyX + (int)MathF.Round((age * age * 22f) + (MathF.Sin((age * 7f) + i) * 2f));
            int y = layout.ChimneyY - 5 - (int)(age * 40f);
            int r = 2 + (int)(age * 3.5f);
            ColorRgba color = s_smoke.WithAlphaFactor(0.46f * (1f - age) * MathF.Min(1f, age * 8f));
            canvas.Ellipse(x, y, r + 1, r - 1, color);
            canvas.Span(x - r + 2, x + r, y - r, color);
        }
    }
}
