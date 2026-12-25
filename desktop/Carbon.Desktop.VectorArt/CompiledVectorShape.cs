// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Graphics.Batching.Common;
using Carbon.Desktop.VectorArt.Rendering;

namespace Carbon.Desktop.VectorArt;

/// <summary>Pre-compiled immutable vector shape ready for zero-allocation batching.</summary>
public readonly struct CompiledVectorShape
{
    /// <summary>Initializes a compiled vector primitive.</summary>
    public CompiledVectorShape(
        VectorShapeKind kind,
        VectorBoneId bone,
        VectorFacingFilter facing,
        Vector2 p0,
        Vector2 p1,
        float rotRad,
        float thickness,
        ColorRgba color,
        bool hasOutline,
        ColorRgba outlineColor,
        float outlineThickness,
        Vector2[]? polygonPoints,
        VectorPaletteRole role = VectorPaletteRole.None,
        float shade = 1f)
    {
        this.Kind = kind;
        this.Bone = bone;
        this.Facing = facing;
        this.P0 = p0;
        this.P1 = p1;
        this.RotRad = rotRad;
        this.Thickness = thickness;
        this.Color = color;
        this.HasOutline = hasOutline;
        this.OutlineColor = outlineColor;
        this.OutlineThickness = outlineThickness;
        this.PolygonPoints = polygonPoints;
        this.Role = role;
        this.Shade = shade;
        (this.LightBand, this.DarkBand) = role is VectorPaletteRole.Skin or VectorPaletteRole.SkinShadow
            ? ShadeRamp.ForSkin(color, shade)
            : ShadeRamp.For(color, shade);
    }

    /// <summary>Primitive shape type.</summary>
    public VectorShapeKind Kind { get; }

    /// <summary>Bound skeleton bone.</summary>
    public VectorBoneId Bone { get; }

    /// <summary>Facing visibility rule.</summary>
    public VectorFacingFilter Facing { get; }

    /// <summary>Primary origin/center point.</summary>
    public Vector2 P0 { get; }

    /// <summary>Radii, dimensions, or end point.</summary>
    public Vector2 P1 { get; }

    /// <summary>Intrinsic rotation in radians.</summary>
    public float RotRad { get; }

    /// <summary>Line/capsule/ring thickness.</summary>
    public float Thickness { get; }

    /// <summary>Fill or stroke RGBA color.</summary>
    public ColorRgba Color { get; }

    /// <summary>Whether an outline surrounds the shape.</summary>
    public bool HasOutline { get; }

    /// <summary>Outline stroke color.</summary>
    public ColorRgba OutlineColor { get; }

    /// <summary>Outline thickness expansion.</summary>
    public float OutlineThickness { get; }

    /// <summary>Polygon vertex coordinates if <see cref="Kind"/> is <see cref="VectorShapeKind.Polygon"/>.</summary>
    public Vector2[]? PolygonPoints { get; }

    /// <summary>Semantic palette substitution role.</summary>
    public VectorPaletteRole Role { get; }

    /// <summary>Cel-shading strength applied to fills; zero draws the fill flat.</summary>
    public float Shade { get; }

    /// <summary>Lit band of <see cref="Color"/>, derived once when the shape is compiled.</summary>
    public ColorRgba LightBand { get; }

    /// <summary>Shaded band of <see cref="Color"/>, derived once when the shape is compiled.</summary>
    public ColorRgba DarkBand { get; }

    /// <summary>Whether the wind bends this shape: its upper vertices sway and its feet stay.</summary>
    public bool Bend { get; init; }

    /// <summary>Returns a copy of this shape with a different <see cref="Shade"/>.</summary>
    /// <param name="shade">New cel-shading strength.</param>
    public CompiledVectorShape WithShade(float shade) =>
        new(
            this.Kind,
            this.Bone,
            this.Facing,
            this.P0,
            this.P1,
            this.RotRad,
            this.Thickness,
            this.Color,
            this.HasOutline,
            this.OutlineColor,
            this.OutlineThickness,
            this.PolygonPoints,
            this.Role,
            shade)
        {
            Bend = this.Bend,
        };
}
