// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Ui.Skin;

/// <summary>Where layout units fall on whole screen pixels at a given scale (screen pixels per layout unit).</summary>
internal static class UiPixelGrid
{
    /// <summary>
    /// Layout units per corner texel at <paramref name="pixelScale"/>: <c>floor(scale)</c> whole screen pixels per texel.
    /// </summary>
    /// <param name="pixelScale">Screen pixels per layout unit.</param>
    /// <returns>The nine-slice corner scale.</returns>
    public static float CornerScale(float pixelScale) =>
        pixelScale == 1f ? 1f : MathF.Max(1f, MathF.Floor(pixelScale)) / pixelScale;

    /// <summary>
    /// Moves every edge of <paramref name="bounds"/> onto the nearest whole screen pixel at <paramref name="pixelScale"/>;
    /// at scale 1 the rectangle stays as it is.
    /// </summary>
    /// <param name="bounds">The rectangle in layout units.</param>
    /// <param name="pixelScale">Screen pixels per layout unit.</param>
    /// <returns>The snapped rectangle, in layout units.</returns>
    public static RectangleF SnapToPixels(in RectangleF bounds, float pixelScale) =>
        pixelScale == 1f ? bounds : Rounded(in bounds, pixelScale);

    /// <summary>Gets the whole screen pixels a line of <paramref name="units"/> is thick.</summary>
    public static float EdgePixels(float units, float pixelScale) => MathF.Max(1f, MathF.Floor((units * pixelScale) + 0.001f));

    /// <summary>
    /// Gets the line of <paramref name="units"/> along one <paramref name="side"/> just inside <paramref name="bounds"/>, in
    /// layout units: the outer edge falls on a screen pixel and the thickness is a whole number of pixels, so the same line
    /// is as thick in every cell. It rounds at every scale.
    /// </summary>
    public static RectangleF EdgeRect(in RectangleF bounds, UiSide side, float units, float pixelScale)
    {
        RectangleF outer = Rounded(in bounds, pixelScale);
        float thickness = EdgePixels(units, pixelScale) / pixelScale;
        float right = Snap(bounds.Right, pixelScale);
        float bottom = Snap(bounds.Bottom, pixelScale);
        return side switch
        {
            UiSide.Top => new RectangleF(outer.X, outer.Y, outer.Width, thickness),
            UiSide.Bottom => new RectangleF(outer.X, bottom - thickness, outer.Width, thickness),
            UiSide.Left => new RectangleF(outer.X, outer.Y, thickness, outer.Height),
            UiSide.Right or _ => new RectangleF(right - thickness, outer.Y, thickness, outer.Height),
        };
    }

    private static RectangleF Rounded(in RectangleF bounds, float pixelScale)
    {
        float left = Snap(bounds.X, pixelScale);
        float top = Snap(bounds.Y, pixelScale);
        return new RectangleF(left, top, Snap(bounds.Right, pixelScale) - left, Snap(bounds.Bottom, pixelScale) - top);
    }

    private static float Snap(float units, float pixelScale) => MathF.Round(units * pixelScale) / pixelScale;
}
