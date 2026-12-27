// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.VectorArt.Dtos;

internal sealed class CvgShapeDto
{
    public string Kind { get; set; } = "ellipse";
    public string Bone { get; set; } = "body";
    public string Facing { get; set; } = "any";
    public string? Role { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    public float Rx { get; set; }
    public float Ry { get; set; }
    public float W { get; set; }
    public float H { get; set; }
    public float X2 { get; set; }
    public float Y2 { get; set; }
    public float Thickness { get; set; } = 1.5f;
    public float RotDeg { get; set; }
    public List<float[]>? Points { get; set; }
    public string Color { get; set; } = "#FFFFFF";
    public string? OutlineColor { get; set; }
    public float OutlineThickness { get; set; } = 1.1f;

    /// <summary>Ground decals only: grass blades, reeds and flower heads that bend in the wind.</summary>
    public bool Bend { get; set; }

    /// <summary>
    /// Structures only: cloth that hangs, and what lies on it. The line it hangs from stays and the wind pushes what is
    /// below, the hem furthest.
    /// </summary>
    public bool Hangs { get; set; }

    /// <summary>Cel-shading strength for fills, 0 draws flat, 1 applies the default bands.</summary>
    public float Shade { get; set; } = 1f;

    /// <summary>
    /// When the shape shows on a phased boss: <c>phase2</c> (second phase and rage), <c>rage</c> (rage only) or
    /// <c>intact</c> (until rage). Unset shows always.
    /// </summary>
    public string? Tag { get; set; }
}
