// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.World.Flight.Moments;

namespace Carbon.Desktop.Rendering.World.Flight.Backdrop;

/// <summary>
/// Where the land pictures stand: below the window until they rise, and larger the nearer the balloon is to them, about the
/// column under the basket and their own lower edge, the near one the most. Never smaller than the picture, so no edge of
/// one shows.
/// </summary>
internal static class LandPlacement
{
    /// <summary>The size of the nearest picture when the balloon is at its lowest.</summary>
    public const float Largest = 1.35f;

    /// <summary>Returns where the picture of <paramref name="depth"/> is laid; on the low preset all move as one.</summary>
    public static StillBox Place(in FlightView view, in LandMoment land, LandDepth depth, bool low)
    {
        (float parallax, float grown) = depth switch
        {
            LandDepth.Far => (0.26f, 1.08f),
            LandDepth.Middle => (0.34f, 1.18f),
            LandDepth.Near or _ => (0.44f, Largest),
        };

        float away = (1f - land.Rise) * view.Rows;
        int row = (int)MathF.Round(away * (low ? 0.36f : parallax));
        if (low)
        {
            return StillBox.At(in view, row);
        }

        float size = 1f + ((grown - 1f) * land.Near);
        float middle = view.Columns * 0.5f;
        StillBox own = StillBox.At(in view, row);
        int width = (int)MathF.Round(own.Width * size);
        int height = (int)MathF.Round(own.Height * size);
        int left = (int)MathF.Floor(middle + ((own.X - middle) * size));
        return new StillBox(left, row + view.Rows - height, width, height);
    }
}
