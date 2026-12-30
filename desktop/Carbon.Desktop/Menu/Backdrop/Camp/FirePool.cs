// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Menu.Backdrop.Camp;

/// <summary>
/// The warm light of the campfire, the lantern and the waystone on the ground, in flat steps that flicker a little. It is
/// added under the things of the camp, so none of them is veiled.
/// </summary>
internal sealed class FirePool : IScenePart
{
    private static readonly ColorRgba s_fire = new(255, 140, 48, 255);
    private static readonly ColorRgba s_rune = new(111, 200, 255, 255);

    public void Draw(ICellCanvas canvas, SceneLayout layout, in SceneMoment moment)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(layout);
        float flicker = moment.SteadyLight ? 0f : (MathF.Sin(moment.Time * 11.5f) * 0.6f) + (MathF.Cos(moment.Time * 18.7f) * 0.4f);
        int y = layout.Ground + 1;
        int x = layout.FireX;

        // Flat steps on the earth, far wider than high. The widest stops at the calm middle.
        int widest = Math.Min(56, layout.CalmLeft - x);
        Step(canvas, x, y, widest, 11, flicker, 0.070f);
        Step(canvas, x, y, Math.Min(42, widest), 8, flicker, 0.085f);
        Step(canvas, x, y - 1, 28, 6, flicker, 0.100f);
        Step(canvas, x, y - 1, 15, 4, flicker, 0.120f);

        int lantern = layout.LanternLightX;
        int hang = layout.LanternLightY;
        Step(canvas, lantern, hang, 13, 13, flicker * 0.4f, 0.055f);
        Step(canvas, lantern, hang, 7, 7, flicker * 0.4f, 0.090f);
        Step(canvas, lantern, layout.Ground + 3, 16, 3, 0f, 0.070f);

        int stone = layout.WaystoneX;
        canvas.Ellipse(stone, layout.Ground - 8, 9, 11, s_rune.WithAlphaFactor(0.09f));
        canvas.Ellipse(stone, layout.Ground - 9, 4, 6, s_rune.WithAlphaFactor(0.16f));
        canvas.Ellipse(stone, layout.Ground + 3, 12, 2, s_rune.WithAlphaFactor(0.14f));
    }

    private static void Step(ICellCanvas canvas, int x, int y, int rx, int ry, float flicker, float strength) =>
        canvas.Ellipse(x, y, rx + (int)MathF.Round(flicker), ry + (int)MathF.Round(flicker * 0.5f), s_fire.WithAlphaFactor(strength * (1f + (flicker * 0.08f))));
}
