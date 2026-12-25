// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt;

/// <summary>
/// Pre-compiled declarative vector artwork and grip metadata for a starter item, tool, weapon, or structure kit.
/// </summary>
public sealed class CompiledItemVectorArt
{
    /// <summary>The most steps a rod's outer part bends to either side.</summary>
    public const int BendSteps = 4;

    // Where along the shaft the bend begins, how far the tip goes at the last step and in how many pieces a line follows.
    private const float BendFrom = 0.35f;
    private const float BendReach = 5f;
    private const int BendPieces = 4;

    private readonly CompiledItemVectorArt? _inHand;
    private CompiledItemVectorArt?[]? _bent;

    /// <summary>Initializes a compiled item vector blueprint.</summary>
    public CompiledItemVectorArt(
        uint itemId,
        string key,
        string displayName,
        byte tier,
        string categoryLabel,
        ColorRgba accentColor,
        Vector2 gripPoint,
        float restAngleRad,
        float worldScale,
        CompiledVectorShape[] shapes,
        bool isHeldVisible = true,
        ColorRgba armorPrimaryColor = default,
        ColorRgba armorSecondaryColor = default,
        ColorRgba armorTrimColor = default)
    {
        this.ItemId = itemId;
        this.Key = key;
        this.DisplayName = displayName;
        this.Tier = tier;
        this.CategoryLabel = categoryLabel;
        this.AccentColor = accentColor;
        this.GripPoint = gripPoint;
        this.RestAngleRad = restAngleRad;
        this.WorldScale = worldScale;
        this.Shapes = shapes;
        this.IsHeldVisible = isHeldVisible;
        ArgumentNullException.ThrowIfNull(shapes);
        this.TipPoint = FindTip(gripPoint, shapes);
        this.ArmorPrimaryColor = armorPrimaryColor;
        this.ArmorSecondaryColor = armorSecondaryColor;
        this.ArmorTrimColor = armorTrimColor;
    }

    /// <summary>Whether holding this item on the active hotbar renders it in the hero's hand at rest.</summary>
    public bool IsHeldVisible { get; }

    /// <summary>Primary color applied to worn armor overlay composites (when item is equipment).</summary>
    public ColorRgba ArmorPrimaryColor { get; }

    /// <summary>Secondary shade color applied to worn armor overlay composites.</summary>
    public ColorRgba ArmorSecondaryColor { get; }

    /// <summary>Trim/highlight accent color applied to worn armor overlay composites.</summary>
    public ColorRgba ArmorTrimColor { get; }

    /// <summary>How the item is carried when not in use.</summary>
    internal HeldRestStyle HeldRest { get; init; }

    /// <summary>Cut of the worn piece (when item is equipment).</summary>
    internal ArmourStyle ArmorStyle { get; init; }

    /// <summary>Cape colour of a worn chest piece; transparent for the plain cape.</summary>
    public ColorRgba ArmorCapeColor { get; init; }

    /// <summary>Domain item ID (<c>1..12</c>).</summary>
    public uint ItemId { get; }

    /// <summary>Canonical item key.</summary>
    public string Key { get; }

    /// <summary>Display name.</summary>
    public string DisplayName { get; }

    /// <summary>Tool/rarity tier (<c>1..3</c>).</summary>
    public byte Tier { get; }

    /// <summary>Category tag shown in RPG tooltips.</summary>
    public string CategoryLabel { get; }

    /// <summary>
    /// Gets the art point farthest from the grip (blade tip, axe head, staff focus): the end of the weapon trail
    /// (<c>docs/art/combat-animation.md</c> §3.5).
    /// </summary>
    public Vector2 TipPoint { get; private init; }

    /// <summary>Tier/rarity accent color.</summary>
    public ColorRgba AccentColor { get; }

    /// <summary>Grip pivot in local <c>[-10..10]</c> design space.</summary>
    public Vector2 GripPoint { get; }

    /// <summary>Resting idle tilt angle in radians.</summary>
    public float RestAngleRad { get; }

    /// <summary>Held world draw scale.</summary>
    public float WorldScale { get; }

    /// <summary>Compiled vector primitives of the item as its icon shows it.</summary>
    public CompiledVectorShape[] Shapes { get; }

    /// <summary>
    /// Gets the item as a hand holds it: this art, unless parts of it show only in the icon (a rod's coiled line and float).
    /// </summary>
    [AllowNull]
    public CompiledItemVectorArt InHand
    {
        get => _inHand ?? this;
        init
        {
            _inHand = value;
            this.TipPoint = value?.TipPoint ?? this.TipPoint;
        }
    }

    /// <summary>
    /// Gets this art with its outer part bent <paramref name="steps"/> steps, clockwise when positive: what lies farther
    /// along the way from grip to tip moves farther. Each bend is made once and kept.
    /// </summary>
    /// <param name="steps">From minus to plus <see cref="BendSteps"/>.</param>
    public CompiledItemVectorArt Bent(int steps)
    {
        steps = Math.Clamp(steps, -BendSteps, BendSteps);
        if (steps == 0 || this.TipPoint == this.GripPoint)
        {
            return this;
        }

        _bent ??= new CompiledItemVectorArt?[(BendSteps * 2) + 1];
        return _bent[steps + BendSteps] ??= this.Bend(steps);
    }

    private CompiledItemVectorArt Bend(int steps)
    {
        List<CompiledVectorShape> shapes = [];
        foreach (CompiledVectorShape shape in this.Shapes)
        {
            switch (shape.Kind)
            {
                case VectorShapeKind.Line:
                    for (int i = 0; i < BendPieces; i++)
                    {
                        Vector2 a = Vector2.Lerp(shape.P0, shape.P1, (float)i / BendPieces);
                        Vector2 b = Vector2.Lerp(shape.P0, shape.P1, (float)(i + 1) / BendPieces);
                        shapes.Add(Moved(in shape, this.Curved(a, steps), this.Curved(b, steps), null));
                    }

                    break;
                case VectorShapeKind.Capsule:
                    shapes.Add(Moved(in shape, this.Curved(shape.P0, steps), this.Curved(shape.P1, steps), null));
                    break;
                case VectorShapeKind.Polygon when shape.PolygonPoints is { Length: > 0 } points:
                    // A ferrule keeps its shape and moves with its middle.
                    Vector2 middle = RigShapePainter.ShapeAnchor(in shape);
                    Vector2 by = this.Curved(middle, steps) - middle;
                    Vector2[] moved = new Vector2[points.Length];
                    for (int i = 0; i < points.Length; i++)
                    {
                        moved[i] = points[i] + by;
                    }

                    shapes.Add(Moved(in shape, shape.P0 + by, shape.P1, moved));
                    break;
                case VectorShapeKind.Polygon:
                case VectorShapeKind.Ellipse:
                case VectorShapeKind.Rect:
                case VectorShapeKind.Ring:
                default:
                    shapes.Add(Moved(in shape, this.Curved(shape.P0, steps), shape.P1, shape.PolygonPoints));
                    break;
            }
        }

        return new CompiledItemVectorArt(
            this.ItemId, this.Key, this.DisplayName, this.Tier, this.CategoryLabel, this.AccentColor, this.GripPoint,
            this.RestAngleRad, this.WorldScale, [.. shapes], this.IsHeldVisible)
        {
            HeldRest = this.HeldRest,
            // The end is the same end as before, wherever it went.
            TipPoint = this.Curved(this.TipPoint, steps),
        };
    }

    private Vector2 Curved(Vector2 point, int steps)
    {
        Vector2 shaft = this.TipPoint - this.GripPoint;
        float length = shaft.Length();
        float along = Vector2.Dot(point - this.GripPoint, shaft) / (length * length);
        if (along <= BendFrom)
        {
            return point;
        }

        float share = MathF.Min(1f, (along - BendFrom) / (1f - BendFrom));
        Vector2 aside = new(-shaft.Y / length, shaft.X / length);
        return point + (aside * BendReach * share * share * steps / BendSteps);
    }

    private static CompiledVectorShape Moved(in CompiledVectorShape s, Vector2 p0, Vector2 p1, Vector2[]? points) =>
        new(s.Kind, s.Bone, s.Facing, p0, p1, s.RotRad, s.Thickness, s.Color, s.HasOutline, s.OutlineColor, s.OutlineThickness, points, s.Role, s.Shade);

    private static Vector2 FindTip(Vector2 grip, CompiledVectorShape[] shapes)
    {
        Vector2 best = grip;
        float bestDist = 0f;
        foreach (CompiledVectorShape shape in shapes)
        {
            if (shape.PolygonPoints is { } points)
            {
                foreach (Vector2 point in points)
                {
                    Consider(point);
                }
            }

            Consider(shape.P0);
            if (shape.Kind is VectorShapeKind.Capsule or VectorShapeKind.Line)
            {
                Consider(shape.P1);
            }
        }

        return best;

        void Consider(Vector2 point)
        {
            float d = Vector2.DistanceSquared(point, grip);
            if (d > bestDist)
            {
                bestDist = d;
                best = point;
            }
        }
    }
}
