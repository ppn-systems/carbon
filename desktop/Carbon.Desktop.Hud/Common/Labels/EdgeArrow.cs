// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Hud.Common.Labels;

/// <summary>Places the arrow at the edge of the screen that says which way an off-screen mark lies (ADR-122 D5).</summary>
internal static class EdgeArrow
{
    /// <summary>The margin kept clear at the left and right, where the HUD columns are.</summary>
    public const float SideMargin = 96f;

    /// <summary>The margin kept clear at the top and bottom, where the banners and the hotbar are.</summary>
    public const float EndMargin = 140f;

    /// <summary>
    /// Returns where the ray from <paramref name="origin"/> along <paramref name="direction"/> leaves the screen inside
    /// the margins.
    /// </summary>
    public static Vector2 Place(Vector2 origin, Vector2 direction, int width, int height)
    {
        float left = MathF.Min(SideMargin, width * 0.25f);
        float top = MathF.Min(EndMargin, height * 0.25f);
        float right = width - left;
        float bottom = height - top;
        Vector2 from = new(Math.Clamp(origin.X, left, right), Math.Clamp(origin.Y, top, bottom));
        Vector2 towards = direction.LengthSquared() > 1e-6f ? Vector2.Normalize(direction) : new Vector2(0f, -1f);
        float reach = float.MaxValue;
        if (MathF.Abs(towards.X) > 1e-4f)
        {
            reach = ((towards.X > 0f ? right : left) - from.X) / towards.X;
        }

        if (MathF.Abs(towards.Y) > 1e-4f)
        {
            reach = MathF.Min(reach, ((towards.Y > 0f ? bottom : top) - from.Y) / towards.Y);
        }

        return from + (towards * reach);
    }
}
