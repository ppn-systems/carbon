// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Testing;

/// <summary>The overlap check the layout tests make.</summary>
internal static class RectangleOverlap
{
    /// <summary>Gets whether the two rectangles share any area.</summary>
    public static bool Intersects(this RectangleF rectangle, in RectangleF other) =>
        rectangle.Left < other.Right && rectangle.Right > other.Left && rectangle.Top < other.Bottom && rectangle.Bottom > other.Top;
}
