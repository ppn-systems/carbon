// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Flight;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>
/// Paints the camp of a balloon moored out in the country (ADR-187 D12), in the balloon's own cells and colours: trodden
/// earth, four mooring posts of which the front two carry lanterns, crates, a coil of rope and a windsock. Cell (0, 0)
/// is the ground under the basket.
/// </summary>
internal static class BalloonCampPainter
{
    /// <summary>Cells from the middle to a lantern post, sideways.</summary>
    public const int LanternColumn = 46;

    /// <summary>The row the lantern posts stand on.</summary>
    public const int LanternFoot = 20;

    /// <summary>Cells from a lantern post's foot up to the middle of its glass.</summary>
    public const int LanternRise = 19;

    private const int RearColumn = 40;
    private const int RearFoot = -22;
    private const int SockColumn = 66;
    private const int SockFoot = -8;
    private const int SockHeight = 46;

    private static readonly ColorRgba s_earthEdge = new(0x6E, 0x52, 0x34, 70);
    private static readonly ColorRgba s_earth = new(0x8A, 0x68, 0x42, 100);
    private static readonly ColorRgba s_pebble = new(0xC2, 0xA8, 0x7C, 150);
    private static readonly ColorRgba s_shadow = new(0x12, 0x16, 0x28, 90);
    private static readonly ColorRgba s_outline = BalloonColors.Of(BalloonMaterial.Outline, 0, glow: 0, night: false);
    private static readonly ColorRgba s_wood = BalloonColors.Of(BalloonMaterial.Wicker, 1, glow: 0, night: false);
    private static readonly ColorRgba s_woodLight = BalloonColors.Of(BalloonMaterial.Wicker, 2, glow: 0, night: false);
    private static readonly ColorRgba s_woodShade = BalloonColors.Of(BalloonMaterial.Wicker, 0, glow: 0, night: false);
    private static readonly ColorRgba s_rope = BalloonColors.Of(BalloonMaterial.Rope, 1, glow: 0, night: false);
    private static readonly ColorRgba s_ropeLight = BalloonColors.Of(BalloonMaterial.Rope, 2, glow: 0, night: false);
    private static readonly ColorRgba s_red = BalloonColors.Of(BalloonMaterial.Crimson, 2, glow: 0, night: false);
    private static readonly ColorRgba s_cream = BalloonColors.Of(BalloonMaterial.Cream, 1, glow: 0, night: false);

    /// <summary>Paints the camp. <paramref name="wave"/> moves the windsock; 0 holds it still.</summary>
    public static void Paint(ICellCanvas canvas, float wave, bool lit)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        PaintGround(canvas);
        Post(canvas, -RearColumn, RearFoot);
        Post(canvas, RearColumn, RearFoot);
        Windsock(canvas, wave);
        LanternPost(canvas, -LanternColumn, lit);
        LanternPost(canvas, LanternColumn, lit);
        Crate(canvas, -72, 6, 16, 14);
        Crate(canvas, -66, -6, 12, 11);
        Crate(canvas, -58, 12, 11, 10);
        Coil(canvas, 66, 14);
    }

    private static void PaintGround(ICellCanvas canvas)
    {
        canvas.Ellipse(0, 1, 58, 27, s_earthEdge);
        canvas.Ellipse(0, 1, 50, 22, s_earth);

        // A trodden way out to the south, and a few pebbles.
        canvas.Ellipse(2, 30, 14, 9, s_earthEdge);
        canvas.Ellipse(5, 40, 8, 5, s_earthEdge);
        canvas.Fill(-34, 9, 3, 2, s_pebble);
        canvas.Fill(27, -11, 2, 2, s_pebble);
        canvas.Fill(18, 17, 3, 2, s_pebble);
        canvas.Fill(-15, -17, 2, 2, s_pebble);
        canvas.Fill(4, 33, 2, 2, s_pebble);
    }

    private static void Post(ICellCanvas canvas, int x, int foot)
    {
        canvas.Ellipse(x + 2, foot, 6, 2, s_shadow);
        canvas.Fill(x - 3, foot - 14, 6, 15, s_outline);
        canvas.Fill(x - 2, foot - 13, 2, 13, s_woodLight);
        canvas.Fill(x, foot - 13, 2, 13, s_wood);
        canvas.Fill(x - 2, foot - 9, 4, 2, s_rope);
        canvas.Fill(x - 2, foot - 7, 4, 1, s_woodShade);
    }

    private static void LanternPost(ICellCanvas canvas, int x, bool lit)
    {
        canvas.Ellipse(x + 2, LanternFoot, 7, 2, s_shadow);
        canvas.Fill(x - 3, LanternFoot - 24, 5, 25, s_outline);
        canvas.Fill(x - 2, LanternFoot - 23, 1, 23, s_woodLight);
        canvas.Fill(x - 1, LanternFoot - 23, 2, 23, s_wood);

        // The arm and the lantern hang toward the balloon.
        int side = -Math.Sign(x);
        int hung = x + (side * 6);
        canvas.Fill(Math.Min(x, hung), LanternFoot - 26, Math.Abs(hung - x) + 2, 3, s_outline);
        canvas.Fill(hung - 3, LanternFoot - LanternRise - 4, 7, 10, s_outline);
        canvas.Fill(hung - 2, LanternFoot - LanternRise - 2, 5, 6, BalloonColors.Of(BalloonMaterial.Glass, 1, glow: 0, night: lit));
        canvas.Fill(hung - 1, LanternFoot - LanternRise - 1, 2, 3, BalloonColors.Of(BalloonMaterial.Glass, 2, glow: 0, night: lit));
    }

    private static void Crate(ICellCanvas canvas, int x, int foot, int width, int height)
    {
        canvas.Ellipse(x + (width / 2) + 2, foot, (width / 2) + 3, 3, s_shadow);
        canvas.Fill(x, foot - height, width, height + 1, s_outline);
        canvas.Fill(x + 1, foot - height + 1, width - 2, 4, s_woodLight);
        canvas.Fill(x + 1, foot - height + 5, width - 2, height - 5, s_wood);
        canvas.Fill(x + 1, foot - (height / 2) + 1, width - 2, 1, s_woodShade);
        canvas.Fill(x + 3, foot - height + 5, 2, height - 5, s_woodShade);
        canvas.Fill(x + width - 5, foot - height + 5, 2, height - 5, s_woodShade);
    }

    private static void Coil(ICellCanvas canvas, int x, int y)
    {
        canvas.Ellipse(x + 1, y + 1, 10, 6, s_shadow);
        canvas.Ellipse(x, y, 9, 5, s_outline);
        canvas.Ellipse(x, y - 1, 8, 4, s_rope);
        canvas.Ellipse(x, y - 1, 5, 2, s_ropeLight);
        canvas.Ellipse(x, y - 1, 2, 1, s_woodShade);
        canvas.Fill(x + 7, y + 2, 8, 2, s_rope);
    }

    private static void Windsock(ICellCanvas canvas, float wave)
    {
        canvas.Ellipse(SockColumn + 3, SockFoot, 6, 2, s_shadow);
        canvas.Fill(SockColumn - 2, SockFoot - SockHeight, 4, SockHeight + 1, s_outline);
        canvas.Fill(SockColumn - 1, SockFoot - SockHeight + 1, 1, SockHeight - 1, s_woodLight);
        canvas.Fill(SockColumn, SockFoot - SockHeight + 1, 1, SockHeight - 1, s_wood);

        // Five bands, each narrower and lower than the one before, that ripple along.
        const int Band = 6;
        for (int i = 0; i < 5; i++)
        {
            int height = 11 - i;
            int lift = wave == 0f ? 0 : (int)MathF.Round(MathF.Sin(wave - (i * 1.1f)) * (0.4f + (i * 0.35f)));
            int x = SockColumn + 2 + (i * Band);
            int y = SockFoot - SockHeight + 1 + i + (i / 2) + lift;
            canvas.Fill(x, y - 1, Band, height + 2, s_outline);
            canvas.Fill(x, y, Band, height, (i & 1) == 0 ? s_red : s_cream);
        }
    }
}
