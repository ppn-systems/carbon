// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Carbon.Desktop.VectorArt.Characters.Armor;
using Carbon.Desktop.VectorArt.Characters.Equipment;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Compiled;

/// <summary>
/// Pre-compiled declarative vector artwork and grip metadata for a starter item, tool, weapon, or structure kit.
/// </summary>
public sealed class CompiledItemVectorArt
{
    private readonly CompiledItemVectorArt? _inHand;
    private BentRod? _rod;

    /// <summary>Initializes a compiled item vector blueprint from what its tip is measured by.</summary>
    /// <param name="gripPoint">Grip pivot in design space.</param>
    /// <param name="shapes">The primitives the icon shows.</param>
    public CompiledItemVectorArt(Vector2 gripPoint, CompiledVectorShape[] shapes)
    {
        ArgumentNullException.ThrowIfNull(shapes);
        this.GripPoint = gripPoint;
        this.Shapes = shapes;
        this.TipPoint = FindTip(gripPoint, shapes);
    }

    /// <summary>Whether holding this item on the active hotbar renders it in the hero's hand at rest.</summary>
    public bool IsHeldVisible { get; init; } = true;

    /// <summary>Primary color applied to worn armor overlay composites (when item is equipment).</summary>
    public ColorRgba ArmorPrimaryColor { get; init; }

    /// <summary>Secondary shade color applied to worn armor overlay composites.</summary>
    public ColorRgba ArmorSecondaryColor { get; init; }

    /// <summary>Trim/highlight accent color applied to worn armor overlay composites.</summary>
    public ColorRgba ArmorTrimColor { get; init; }

    /// <summary>How the item is carried when not in use.</summary>
    internal HeldRestStyle HeldRest { get; init; }

    /// <summary>Cut of the worn piece (when item is equipment).</summary>
    internal ArmourStyle ArmorStyle { get; init; }

    /// <summary>Cape colour of a worn chest piece; transparent for the plain cape.</summary>
    public ColorRgba ArmorCapeColor { get; init; }

    /// <summary>Domain item ID (<c>1..12</c>).</summary>
    public required uint ItemId { get; init; }

    /// <summary>Canonical item key.</summary>
    public required string Key { get; init; }

    /// <summary>Display name.</summary>
    public required string DisplayName { get; init; }

    /// <summary>Tool/rarity tier (<c>1..3</c>).</summary>
    public required byte Tier { get; init; }

    /// <summary>Category tag shown in RPG tooltips.</summary>
    public required string CategoryLabel { get; init; }

    /// <summary>
    /// Gets the art point farthest from the grip (blade tip, axe head, staff focus): the end of the weapon trail
    /// (<c>docs/art/combat-animation.md</c> §3.5).
    /// </summary>
    public Vector2 TipPoint { get; internal init; }

    /// <summary>Tier/rarity accent color.</summary>
    public required ColorRgba AccentColor { get; init; }

    /// <summary>Grip pivot in local <c>[-10..10]</c> design space.</summary>
    public Vector2 GripPoint { get; }

    /// <summary>Resting idle tilt angle in radians.</summary>
    public required float RestAngleRad { get; init; }

    /// <summary>Held world draw scale.</summary>
    public required float WorldScale { get; init; }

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
    /// Gets this art with its outer part bent <paramref name="steps"/> steps, clockwise when positive (<see cref="BentRod"/>).
    /// </summary>
    /// <param name="steps">From minus to plus <see cref="BentRod.Steps"/>.</param>
    public CompiledItemVectorArt Bent(int steps) =>
        steps == 0 || this.TipPoint == this.GripPoint ? this : (_rod ??= new BentRod(this)).By(steps);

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
