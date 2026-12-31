// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.VectorArt.Compiled.Rigs;
using Carbon.Desktop.VectorArt.Dtos;
using Carbon.Desktop.VectorArt.Dtos.Rigs;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Compilation.Rigs;

/// <summary>Compiles the <c>markers</c> of a rig: its eyes, its crown and the glow of its eyes.</summary>
internal static class RigMarkerCompiler
{
    public static RigMarkers Compile(CvgEntityRigDto dto, ColorRgba accent)
    {
        Vector2 overHead = new(0f, -RigProportions.HeadTop(dto));
        if (dto.Markers is not { } markers)
        {
            return new RigMarkers([], [], overHead, accent);
        }

        return new RigMarkers(
            Points(markers.Eyes),
            Points(markers.EyesSide),
            markers.Crown is { } crown ? new Vector2(crown.X, crown.Y) : overHead,
            string.IsNullOrWhiteSpace(markers.EyeGlowColor) ? accent : CvgGeometryParser.ParseColor(markers.EyeGlowColor, dto.Palette));
    }

    private static Vector2[] Points(List<CvgPointDto> points)
    {
        if (points.Count == 0)
        {
            return [];
        }

        Vector2[] result = new Vector2[points.Count];
        for (int i = 0; i < points.Count; i++)
        {
            result[i] = new Vector2(points[i].X, points[i].Y);
        }

        return result;
    }
}
