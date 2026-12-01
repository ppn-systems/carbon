// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.PostProcessing;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Hud.Crafting;

/// <summary>
/// The subtle arcane glint of an enchanted item (ADR-052), drawn as crisp pixel blocks snapped to whole pixels: violet
/// corner ticks mark the slot at every quality; from medium quality one four-point star per enchant line twinkles on the
/// icon; at high quality a staircase sheen also crosses the slot every few seconds. Geometry pass, over the icon.
/// </summary>
internal static class EnchantGlint
{
    /// <summary>Main glint violet.</summary>
    internal static readonly ColorRgba Violet = new(167, 139, 250, 255);

    /// <summary>Star core highlight.</summary>
    internal static readonly ColorRgba Core = new(245, 243, 255, 255);

    /// <summary>Corner tick shade.</summary>
    internal static readonly ColorRgba Deep = new(109, 40, 217, 255);

    private const float SheenPeriod = 2.8f;

    // Star anchors inside the slot (fractions of the rect), one per line, away from the badge and the durability bar.
    private static readonly Vector2[] s_anchors = [new(0.24f, 0.22f), new(0.78f, 0.30f), new(0.30f, 0.74f), new(0.72f, 0.66f)];

    /// <summary>Draws the glint of an item with <paramref name="lineCount"/> enchant lines over <paramref name="rect"/>.</summary>
    /// <param name="batch">Geometry batch.</param>
    /// <param name="rect">Slot rectangle.</param>
    /// <param name="lineCount">Enchant lines (<c>0</c> draws nothing).</param>
    /// <param name="scale">UI scale (pixel block size).</param>
    /// <param name="animTime">HUD clock in seconds.</param>
    /// <param name="quality">Graphics quality.</param>
    public static void DrawSlot(GeometryBatch batch, in RectangleF rect, int lineCount, float scale, float animTime, GraphicsQuality quality)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (lineCount <= 0)
        {
            return;
        }

        float px = MathF.Max(1f, MathF.Round(1.5f * scale));
        DrawCornerTicks(batch, in rect, px);
        if (quality == GraphicsQuality.Low)
        {
            return;
        }

        int stars = Math.Min(lineCount, s_anchors.Length);
        for (int i = 0; i < stars; i++)
        {
            // Each star twinkles on its own phase: a dot, then a cross, then a long cross at the peak.
            float wave = MathF.Sin((animTime * 2.1f) + (i * 1.9f));
            if (wave < -0.2f)
            {
                continue;
            }

            int arm = wave > 0.75f ? 2 : wave > 0.25f ? 1 : 0;
            Vector2 at = new(rect.X + (rect.Width * s_anchors[i].X), rect.Y + (rect.Height * s_anchors[i].Y));
            DrawStar(batch, at, px, arm, wave > 0.75f ? 1f : 0.8f);
        }

        if (quality == GraphicsQuality.High)
        {
            DrawSheen(batch, in rect, px, animTime);
        }
    }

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

    // Three-block L ticks in each corner, so an enchanted slot reads at a glance even with effects off.
    private static void DrawCornerTicks(GeometryBatch batch, in RectangleF rect, float px)
    {
        float l = MathF.Floor(rect.X + px);
        float t = MathF.Floor(rect.Y + px);
        float r = MathF.Floor(rect.Right - (2f * px));
        float b = MathF.Floor(rect.Bottom - (2f * px));
        ColorRgba c = Violet.WithAlphaFactor(0.85f);
        batch.FillRectangle(new RectangleF(l, t, px * 3f, px), c);
        batch.FillRectangle(new RectangleF(l, t, px, px * 3f), c);
        batch.FillRectangle(new RectangleF(r - (px * 2f), t, px * 3f, px), c);
        batch.FillRectangle(new RectangleF(r, t, px, px * 3f), c);
        batch.FillRectangle(new RectangleF(l, b, px * 3f, px), Deep);
        batch.FillRectangle(new RectangleF(l, b - (px * 2f), px, px * 3f), Deep);
        batch.FillRectangle(new RectangleF(r - (px * 2f), b, px * 3f, px), Deep);
        batch.FillRectangle(new RectangleF(r, b - (px * 2f), px, px * 3f), Deep);
    }

    // A one-block 45 degree staircase sweeping from bottom-left to top-right, clipped to the slot.
    private static void DrawSheen(GeometryBatch batch, in RectangleF rect, float px, float animTime)
    {
        float phase = animTime / SheenPeriod % 1f;
        if (phase > 0.45f)
        {
            return;
        }

        int steps = (int)MathF.Ceiling((rect.Width + rect.Height) / px);
        float offset = phase / 0.45f * (rect.Width + rect.Height);
        ColorRgba sheen = Core.WithAlphaFactor(0.28f);
        for (int s = 0; s < steps; s++)
        {
            float x = MathF.Floor(rect.X + (s * px));
            float y = MathF.Floor(rect.Bottom - offset + (s * px));
            if (x < rect.X + px || x > rect.Right - (2f * px) || y < rect.Y + px || y > rect.Bottom - (2f * px))
            {
                continue;
            }

            batch.FillRectangle(new RectangleF(x, y, px, px), sheen);
            batch.FillRectangle(new RectangleF(x + px, y, px, px), Violet.WithAlphaFactor(0.18f));
        }
    }
}
