// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt;

/// <summary>
/// Pre-compiled declarative vector artwork and grip metadata for a starter item, tool, weapon, or structure kit.
/// </summary>
public sealed class CompiledItemVectorArt
{
    private readonly CompiledItemVectorArt? _inHand;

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
