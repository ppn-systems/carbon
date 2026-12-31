// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Inventory.Bags;

/// <summary>
/// How tall the bag's figure stands and where, so that it, its hat and what it holds stay inside its well (ADR-188): at
/// its full height while that fits, else smaller by as much as the longest of them needs.
/// </summary>
internal static class HeroFigureFit
{
    /// <summary>The figure's height when nothing it holds or wears needs a smaller one.</summary>
    internal const float FullHeight = 136f;

    private const float FootInset = 16f;

    // Kept free inside the well: the figure's breathing moves it, and an art pixel may land past the shape it stands for.
    private const float Margin = 5f;

    // A held thing reaches to the side, so the figure stands this far left of the middle while there is room.
    private const float HeldShift = 13f;

    /// <summary>Gets where the figure stands before anything about it is known.</summary>
    public static (Vector2 Feet, float Height) Full(in RectangleF well, bool holds) =>
        (new Vector2(well.X + MathF.Floor(well.Width * 0.5f) - (holds ? HeldShift : 0f), well.Bottom - FootInset), FullHeight);

    /// <summary>
    /// Fits a figure that covered <paramref name="drawn"/> when drawn at <see cref="Full"/>: the same place and height when
    /// that was inside <paramref name="well"/>, else moved, and shrunk when moving is not enough.
    /// </summary>
    public static (Vector2 Feet, float Height) Fit(in RectangleF well, bool holds, in RectangleF drawn)
    {
        (Vector2 feet, float height) = Full(in well, holds);
        float left = MathF.Max(0f, feet.X - drawn.Left);
        float right = MathF.Max(0f, drawn.Right - feet.X);
        float up = MathF.Max(0f, feet.Y - drawn.Top);
        float share = MathF.Min(1f, (well.Width - (2f * Margin)) / MathF.Max(1f, left + right));
        share = MathF.Min(share, (feet.Y - well.Y - Margin) / MathF.Max(1f, up));
        float least = well.X + Margin + (left * share);
        float most = well.Right - Margin - (right * share);
        return (new Vector2(MathF.Max(least, MathF.Min(feet.X, most)), feet.Y), height * share);
    }
}
