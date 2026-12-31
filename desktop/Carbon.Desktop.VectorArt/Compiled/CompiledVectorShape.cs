// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.VectorArt.Compiled.Rigs;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Compiled;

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

    /// <summary>Whether this shape is cloth, or lies on it: the line it hangs from stays and its hem is pushed by the wind.</summary>
    public bool Hangs { get; init; }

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
            Hangs = this.Hangs,
        };

    /// <summary>Gets whether a rig seen from <paramref name="view"/> draws this shape.</summary>
    /// <param name="view">The view.</param>
    internal bool IsSeenFrom(RigView view) => this.Facing switch
    {
        VectorFacingFilter.South => view == RigView.Front,
        VectorFacingFilter.Side => view == RigView.Side,
        VectorFacingFilter.North => view == RigView.Back,
        VectorFacingFilter.NotNorth => view != RigView.Back,
        VectorFacingFilter.NotSide => view != RigView.Side,
        VectorFacingFilter.Any or _ => true,
    };

    /// <summary>Widens <paramref name="min"/> and <paramref name="max"/> to take in this shape as authored, unposed.</summary>
    /// <param name="min">Upper-left corner so far, in design units.</param>
    /// <param name="max">Lower-right corner so far, in design units.</param>
    public void Grow(ref Vector2 min, ref Vector2 max)
    {
        switch (this.Kind)
        {
            case VectorShapeKind.Ellipse:
            case VectorShapeKind.Ring:
                min = Vector2.Min(min, this.P0 - this.P1);
                max = Vector2.Max(max, this.P0 + this.P1);
                break;

            case VectorShapeKind.Rect:
                min = Vector2.Min(min, this.P0);
                max = Vector2.Max(max, this.P0 + this.P1);
                break;

            case VectorShapeKind.Capsule:
            case VectorShapeKind.Line:
                Vector2 half = new(this.Thickness * 0.5f);
                min = Vector2.Min(min, Vector2.Min(this.P0, this.P1) - half);
                max = Vector2.Max(max, Vector2.Max(this.P0, this.P1) + half);
                break;

            case VectorShapeKind.Polygon:
                foreach (Vector2 point in this.PolygonPoints ?? [])
                {
                    min = Vector2.Min(min, point);
                    max = Vector2.Max(max, point);
                }

                break;

            default:
                break;
        }
    }

    /// <summary>Gets a representative point of the shape in design units (its centre, or its vertex mean).</summary>
    public Vector2 Anchor()
    {
        if (this.Kind == VectorShapeKind.Polygon && this.PolygonPoints is { Length: > 0 } points)
        {
            Vector2 sum = Vector2.Zero;
            for (int i = 0; i < points.Length; i++)
            {
                sum += points[i];
            }

            return sum / points.Length;
        }

        return this.Kind is VectorShapeKind.Capsule or VectorShapeKind.Line ? (this.P0 + this.P1) * 0.5f : this.P0;
    }
}
