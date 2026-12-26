// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.VectorArt.Rendering;

/// <summary>
/// What one draw of a rig holds, the same wherever in the layers it is painted: the item, the hand it is in and the state
/// of the swing. The layers decide when; this hands it to <see cref="HeldItemRenderer"/>.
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

    /// <summary>Draws the item in <paramref name="frontArm"/> and returns where its tip landed.</summary>
    public Vector2? Draw(GeometryBatch batch, in BonePose frontArm)
    {
        ActionState action = this.Action;
        VisualEquipmentLoadout equipment = this.Equipment;
        return HeldItemRenderer.Draw(batch, this.Rig, this.Item!, this.FootPosition, this.Direction, this.UniformScale, this.MirrorX, in frontArm, in action, this.SwingTimer, this.RestWeight, equipment.WeaponUpgradeLevel, this.Stretch.X, this.Stretch.Y, equipment.WeaponEnchantLines, this.Time, this.Fist, this.ReduceFlashes, this.TipAngle, this.Bend);
    }
}
