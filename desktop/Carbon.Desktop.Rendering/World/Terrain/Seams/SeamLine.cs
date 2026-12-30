// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Terrain.Shores;
using Carbon.Desktop.Rendering.World.Terrain.Shores.Edges;

namespace Carbon.Desktop.Rendering.World.Terrain.Seams;

/// <summary>
/// Where the drawn line between two grounds lies, a pure function of world position: waves of about three tiles and one
/// tile and a jitter, held to <see cref="Bound"/> art pixels into either side.
/// </summary>
internal static class SeamLine
{
    /// <summary>The most art pixels the line goes into either side.</summary>
    public const int Bound = GroundEdge.DeepestLine;

    private const float LongPixels = 66f;
    private const float ShortPixels = 23f;

    /// <summary>Gets the line at an art pixel: positive into the weaker side.</summary>
    public static int Offset(int pixelX, int pixelY)
    {
        float along = pixelX + (0.43f * pixelY);
        float across = pixelY - (0.39f * pixelX);
        float drift = 0.45f * ShoreLine.Noise(pixelX, pixelY, 40, 0x5EA1u);
        float value = (5f * ShoreLine.Sine((along / LongPixels) + drift)) +
            (2f * ShoreLine.Sine((across / ShortPixels) - (drift * 2f))) +
            ShoreLine.Noise(pixelX, pixelY, 3, 0x5EA2u);
        return (int)MathF.Round(Math.Clamp(value, -Bound, Bound));
    }

    /// <summary>Gets the line of a seam edge at a column along it.</summary>
    public static int At(in GroundEdge edge, int column)
    {
        int perp = ArtPixels.At(edge.PerpFrom);
        return edge.Upright ? Offset(perp, column) : Offset(column, perp);
    }
}
