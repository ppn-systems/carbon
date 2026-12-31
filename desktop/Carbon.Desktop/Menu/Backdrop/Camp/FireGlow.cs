// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Menu.Backdrop.Camp;

/// <summary>The faint glow that lies over the things around a light: the fire, the lantern and the waystone.</summary>
internal sealed class FireGlow : IScenePart
{
    private static readonly ColorRgba s_glow = new(255, 140, 48, 255);
    private static readonly ColorRgba s_rune = new(111, 200, 255, 255);

    public void Draw(ICellCanvas canvas, SceneLayout layout, in SceneMoment moment)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(layout);
        float flicker = moment.SteadyLight ? 0f : (MathF.Sin(moment.Time * 11.5f) * 0.6f) + (MathF.Cos(moment.Time * 18.7f) * 0.4f);
        int x = layout.FireX;
        int y = layout.Ground - 7;
        canvas.Ellipse(x, y, 13 + (int)MathF.Round(flicker), 12, s_glow.WithAlphaFactor(0.028f));
        canvas.Ellipse(x, y, 8 + (int)MathF.Round(flicker), 8, s_glow.WithAlphaFactor(0.040f));
        canvas.Ellipse(layout.LanternLightX, layout.LanternLightY, 6, 6, s_glow.WithAlphaFactor(0.10f));
        canvas.Ellipse(layout.WaystoneX, layout.Ground - 9, 8, 10, s_rune.WithAlphaFactor(0.09f));
        canvas.Ellipse(layout.WaystoneX, layout.Ground - 9, 3, 5, s_rune.WithAlphaFactor(0.22f));
    }
}
