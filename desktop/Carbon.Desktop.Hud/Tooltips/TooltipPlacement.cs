// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Tooltips;

/// <summary>
/// Where a tooltip goes: beside the hovered rectangle and never over it, outside the window when there is room there,
/// always on screen (docs/art/hud-ui.md). Pure geometry.
/// </summary>
internal static class TooltipPlacement
{
    private const float Gap = 8f;
    private const float Margin = 12f;

    /// <summary>Places a tooltip of <paramref name="size"/> for the hovered <paramref name="anchor"/>.</summary>
    /// <param name="size">Tooltip size.</param>
    /// <param name="anchor">The hovered rectangle.</param>
    /// <param name="window">The window the anchor is in; empty when there is none.</param>
    /// <param name="viewportWidth">Canvas width.</param>
    /// <param name="viewportHeight">Canvas height.</param>
    /// <param name="keepClear">Something else that must stay visible (the other party's offer); empty when there is none.</param>
    /// <returns>The tooltip bounds.</returns>
    public static RectangleF Place(Vector2 size, in RectangleF anchor, in RectangleF window, int viewportWidth, int viewportHeight, in RectangleF keepClear = default)
    {
        float w = size.X;
        float h = size.Y;
        float maxX = MathF.Max(Margin, viewportWidth - w - Margin);
        float maxY = MathF.Max(Margin, viewportHeight - h - Margin);
        float besideY = Math.Clamp(anchor.Y, Margin, maxY);
        float stackedX = Math.Clamp(MathF.Floor(anchor.X + ((anchor.Width - w) * 0.5f)), Margin, maxX);
        bool preferRight = anchor.X + (anchor.Width * 0.5f) >= window.X + (window.Width * 0.5f);
        RectangleF screen = new(Margin, Margin, maxX + w - Margin, maxY + h - Margin);
        float right = preferRight ? window.Right + Gap : window.X - Gap - w;
        float left = preferRight ? window.X - Gap - w : window.Right + Gap;

        // NaN makes every candidate built from an absent keepClear fail the screen test.
        RectangleF clear = keepClear.Width > 0f && keepClear.Height > 0f ? keepClear : new RectangleF(float.NaN, float.NaN, 0f, 0f);
        bool leftOfClear = anchor.X + (anchor.Width * 0.5f) < clear.X + (clear.Width * 0.5f);
        float offClearX = leftOfClear ? MathF.Min(stackedX, clear.X - Gap - w) : MathF.Max(stackedX, clear.Right + Gap);

        // In order of preference: outside the window (the nearer side first), beside the anchor, above it, below it; then
        // the same around keepClear: under or over the anchor but clear of it, under or over it, beside it.
        ReadOnlySpan<Vector2> candidates =
        [
            new(window.Width > 0f ? right : -w, besideY),
            new(window.Width > 0f ? left : -w, besideY),
            new(anchor.Right + Gap, besideY),
            new(anchor.X - Gap - w, besideY),
            new(stackedX, anchor.Y - Gap - h),
            new(stackedX, anchor.Bottom + Gap),
            new(offClearX, anchor.Bottom + Gap),
            new(offClearX, anchor.Y - Gap - h),
            new(stackedX, clear.Bottom + Gap),
            new(stackedX, clear.Y - Gap - h),
            new(clear.X - Gap - w, besideY),
            new(clear.Right + Gap, besideY),
        ];
        foreach (Vector2 at in candidates)
        {
            RectangleF box = new(at.X, at.Y, w, h);
            if (box.X >= screen.X && box.Right <= screen.Right && box.Y >= screen.Y && box.Bottom <= screen.Bottom &&
                !Overlaps(in box, in anchor) && !Overlaps(in box, in keepClear))
            {
                return box;
            }
        }

        // Nothing is free: the roomier side of the anchor. keepClear still wins over staying on screen.
        RectangleF fallback = new(viewportWidth - anchor.Right >= anchor.X ? maxX : Margin, besideY, w, h);
        return !Overlaps(in fallback, in keepClear)
            ? fallback
            : new RectangleF(keepClear.X >= viewportWidth - keepClear.Right ? keepClear.X - Gap - w : keepClear.Right + Gap, besideY, w, h);
    }

    private static bool Overlaps(in RectangleF a, in RectangleF b) =>
        b.Width > 0f && b.Height > 0f && a.X < b.Right && a.Right > b.X && a.Y < b.Bottom && a.Bottom > b.Y;
}
