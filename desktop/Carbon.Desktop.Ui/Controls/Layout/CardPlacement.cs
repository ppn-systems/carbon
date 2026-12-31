// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Ui.Controls.Layout;

/// <summary>
/// Where a card or a tip goes: beside the hovered cell or row with their tops level, on the side with more room, else on
/// the other side, below or above. It stays on the screen and never covers the cell or a rectangle the window names.
/// </summary>
internal static class CardPlacement
{
    public const float Gap = 8f;
    public const float Margin = 12f;

    public static RectangleF Place(Vector2 size, in RectangleF anchor, int viewportWidth, int viewportHeight, in RectangleF keepClear = default)
    {
        float w = size.X;
        float h = size.Y;
        float maxX = MathF.Max(Margin, viewportWidth - w - Margin);
        float maxY = MathF.Max(Margin, viewportHeight - h - Margin);
        float besideY = Math.Clamp(anchor.Y, Margin, maxY);
        float stackedX = Math.Clamp(MathF.Floor(anchor.X + ((anchor.Width - w) * 0.5f)), Margin, maxX);
        bool preferRight = viewportWidth - anchor.Right >= anchor.X;
        RectangleF screen = new(Margin, Margin, maxX + w - Margin, maxY + h - Margin);
        float right = anchor.Right + Gap;
        float left = anchor.X - Gap - w;

        // NaN makes every candidate built from an absent keepClear fail the screen test.
        RectangleF clear = keepClear.Width > 0f && keepClear.Height > 0f ? keepClear : new RectangleF(float.NaN, float.NaN, 0f, 0f);
        bool leftOfClear = anchor.X + (anchor.Width * 0.5f) < clear.X + (clear.Width * 0.5f);
        float offClearX = leftOfClear ? MathF.Min(stackedX, clear.X - Gap - w) : MathF.Max(stackedX, clear.Right + Gap);

        ReadOnlySpan<Vector2> candidates =
        [
            new(preferRight ? right : left, besideY),
            new(preferRight ? left : right, besideY),
            new(stackedX, anchor.Bottom + Gap),
            new(stackedX, anchor.Y - Gap - h),
            new(stackedX, clear.Y - Gap - h),
            new(stackedX, clear.Bottom + Gap),
            new(offClearX, anchor.Bottom + Gap),
            new(offClearX, anchor.Y - Gap - h),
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
        RectangleF fallback = new(preferRight ? maxX : Margin, besideY, w, h);
        return !Overlaps(in fallback, in keepClear)
            ? fallback
            : new RectangleF(keepClear.X >= viewportWidth - keepClear.Right ? keepClear.X - Gap - w : keepClear.Right + Gap, besideY, w, h);
    }

    private static bool Overlaps(in RectangleF a, in RectangleF b) =>
        b.Width > 0f && b.Height > 0f && a.X < b.Right && a.Right > b.X && a.Y < b.Bottom && a.Bottom > b.Y;
}
