// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Minimap;

/// <summary>
/// The round minimap as horizontal strips: the terrain's source rectangles are cut to these, so nothing is drawn outside
/// the circle and the map needs no square behind it and no mask over it.
/// </summary>
internal static class MinimapDisc
{
    /// <summary>Height of one strip.</summary>
    internal const float StripHeight = 2f;

    /// <summary>Gets whether <paramref name="point"/> is on the disc of <paramref name="map"/>, its bezel included.</summary>
    internal static bool Contains(in RectangleF map, Vector2 point)
    {
        float radius = (map.Width * 0.5f) + HudColumnLayout.MapBezel;
        return Vector2.DistanceSquared(point, new Vector2(map.Center.X, map.Center.Y)) <= radius * radius;
    }

    /// <summary>Gets how many strips cover <paramref name="map"/>.</summary>
    internal static int StripCount(in RectangleF map) => (int)MathF.Ceiling(map.Height / StripHeight);

    /// <summary>Gets strip <paramref name="index"/> of the circle inscribed in <paramref name="map"/>, on whole pixels.</summary>
    internal static RectangleF Strip(in RectangleF map, int index)
    {
        float radius = map.Width * 0.5f;
        float top = map.Y + (index * StripHeight);
        float fromCentre = top + (StripHeight * 0.5f) - map.Center.Y;
        float half = MathF.Round(MathF.Sqrt(MathF.Max(0f, (radius * radius) - (fromCentre * fromCentre))));
        return new RectangleF(map.Center.X - half, top, half * 2f, StripHeight);
    }
}
