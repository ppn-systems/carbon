// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Rendering.Shapes;

namespace Carbon.Desktop.VectorArt.Rendering.Rigs;

/// <summary>What stays the same while the shapes of one figure are drawn.</summary>
internal readonly ref struct RigFigure
{
    /// <summary>One posed figure.</summary>
    /// <param name="rig">Its rig, for the joints.</param>
    /// <param name="bones">Its posed bones.</param>
    /// <param name="origin">Where its foot stands.</param>
    /// <param name="scale">Design units to world units; a negative horizontal scale mirrors.</param>
    /// <param name="view">The way it is seen.</param>
    /// <param name="colouring">How its shapes are coloured.</param>
    public RigFigure(
        CompiledVectorRig rig,
        ReadOnlySpan<BonePose> bones,
        Vector2 origin,
        Vector2 scale,
        RigView view,
        in ShapeColouring colouring)
    {
        this.Rig = rig;
        this.Bones = bones;
        this.Origin = origin;
        this.Scale = scale;
        this.View = view;
        this.Colouring = colouring;
    }

    /// <summary>Gets the rig.</summary>
    public CompiledVectorRig Rig { get; }

    /// <summary>Gets the posed bones, by <see cref="VectorBoneId"/>.</summary>
    public ReadOnlySpan<BonePose> Bones { get; }

    /// <summary>Gets where the foot stands.</summary>
    public Vector2 Origin { get; }

    /// <summary>Gets the two scales of design units.</summary>
    public Vector2 Scale { get; }

    /// <summary>Gets the way the figure is seen.</summary>
    public RigView View { get; }

    /// <summary>Gets how its shapes are coloured.</summary>
    public ShapeColouring Colouring { get; }
}
