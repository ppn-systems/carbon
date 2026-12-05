// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Hud.Crafting;

/// <summary>
/// The Enchant tab's arcane palette and its pixel four-point star (ADR-052). Enchanted items themselves are drawn with
/// the category-coloured aura (<c>EnchantAura</c>, prompt #19), which replaced the old slot glint.
/// </summary>
internal static class EnchantGlint
{
    /// <summary>Main glint violet.</summary>
    internal static readonly ColorRgba Violet = new(167, 139, 250, 255);

    /// <summary>Star core highlight.</summary>
    internal static readonly ColorRgba Core = new(245, 243, 255, 255);

    /// <summary>Corner tick shade.</summary>
    internal static readonly ColorRgba Deep = new(109, 40, 217, 255);

    /// <summary>Light violet of enchant titles and the ready Enchant button rim.</summary>
    internal static readonly ColorRgba Lavender = new(196, 181, 253, 255);

    /// <summary>Fill of the picked scroll, the active Enchant tab and the Enchant button.</summary>
    internal static readonly ColorRgba Wash = new(52, 36, 92, 245);

    /// <summary>Hovered <see cref="Wash"/>.</summary>
    internal static readonly ColorRgba WashHover = new(92, 64, 150, 245);

    /// <summary>Draws a pixel four-point star centred on <paramref name="center"/> with arms of <paramref name="arm"/> blocks.</summary>
    /// <param name="batch">Geometry batch.</param>
    /// <param name="center">Centre in pixels.</param>
    /// <param name="px">Block size.</param>
    /// <param name="arm">Arm length in blocks (0 = a lone dot).</param>
    /// <param name="alpha">Opacity factor.</param>
    public static void DrawStar(GeometryBatch batch, Vector2 center, float px, int arm, float alpha)
    {
        ArgumentNullException.ThrowIfNull(batch);
        float cx = MathF.Floor(center.X - (px * 0.5f));
        float cy = MathF.Floor(center.Y - (px * 0.5f));
        ColorRgba violet = Violet.WithAlphaFactor(alpha);
        for (int k = 1; k <= arm; k++)
        {
            float d = k * px;
            ColorRgba tip = k == arm ? violet.WithAlphaFactor(0.7f) : violet;
            batch.FillRectangle(new RectangleF(cx - d, cy, px, px), tip);
            batch.FillRectangle(new RectangleF(cx + d, cy, px, px), tip);
            batch.FillRectangle(new RectangleF(cx, cy - d, px, px), tip);
            batch.FillRectangle(new RectangleF(cx, cy + d, px, px), tip);
        }

        batch.FillRectangle(new RectangleF(cx, cy, px, px), Core.WithAlphaFactor(alpha));
    }
}
