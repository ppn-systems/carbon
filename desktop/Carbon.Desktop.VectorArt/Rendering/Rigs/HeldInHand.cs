// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Rendering.Rigs;

/// <summary>
/// What one draw of a rig holds, the same wherever in the layers it is painted: the item, the hand it is in and the state
/// of the swing. The layers decide when; <see cref="HeldItemRenderer"/> reads it.
/// </summary>
internal readonly record struct HeldInHand
{
    public CompiledVectorRig Rig { get; init; }

    /// <summary>Gets the item; <see langword="null"/> holds nothing.</summary>
    public CompiledItemVectorArt? Item { get; init; }

    public Vector2 FootPosition { get; init; }

    public Direction8 Direction { get; init; }

    public float UniformScale { get; init; }

    public bool MirrorX { get; init; }

    public ActionState Action { get; init; }

    public float SwingTimer { get; init; }

    public float RestWeight { get; init; }

    public VisualEquipmentLoadout Equipment { get; init; }

    public Vector2 Stretch { get; init; }

    public float Time { get; init; }

    public ColorRgba Fist { get; init; }

    public bool ReduceFlashes { get; init; }

    public float? TipAngle { get; init; }

    public int Bend { get; init; }
}
