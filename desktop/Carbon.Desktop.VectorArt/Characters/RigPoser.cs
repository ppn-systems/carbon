// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;

namespace Carbon.Desktop.VectorArt.Characters;

/// <summary>
/// What a modular rig does on top of its clips, the same for everything that asks where a hand is: the renderer and the
/// weapon trail. Profile arms turn about their own shoulders, a run leans only where forward can be seen, and the front
/// arm carries a shoulder weapon or a staff.
/// </summary>
internal static class RigPoser
{
    /// <summary>Where the near arm of a profile hangs from; the bone pivots sit at the front view's shoulders.</summary>
    internal static readonly Vector2 ProfileNearShoulder = new(2f, -19.2f);

    /// <summary>Where the far arm of a profile hangs from.</summary>
    internal static readonly Vector2 ProfileFarShoulder = new(-2.2f, -19.2f);

    private const float EatingBend = 0.85f;

    internal static bool IsModularHuman(CompiledVectorRig rig) =>
        rig.SupportsModularHuman || string.Equals(rig.Id, "base_hero", StringComparison.OrdinalIgnoreCase);

    /// <summary>Gets the view an octant shows: north from behind, south from the front, every other from the side.</summary>
    internal static RigView ViewOf(Direction8 direction) =>
        ViewOf(direction == Direction8.North, direction is not (Direction8.North or Direction8.South));

    /// <summary>Gets the view a facing shows.</summary>
    internal static RigView ViewOf(bool isNorth, bool isSide) => isNorth ? RigView.Back : isSide ? RigView.Side : RigView.Front;

    /// <summary>Poses an evaluated skeleton and returns how much of the held item's rest pose applies.</summary>
    /// <param name="rig">The rig; only a modular human is posed.</param>
    /// <param name="bones">Its evaluated bones.</param>
    /// <param name="view">The view.</param>
    /// <param name="clip">The clip that was evaluated.</param>
    /// <param name="item">The held item, or <see langword="null"/>.</param>
    /// <param name="action">The active action.</param>
    /// <param name="swingTimer">Swing seconds when no action is active.</param>
    /// <returns>1 while the item is carried at rest, 0 while the hands do something else.</returns>
    internal static float Pose(
        CompiledVectorRig rig,
        Span<BonePose> bones,
        RigView view,
        string clip,
        CompiledItemVectorArt? item,
        in ActionState action,
        float swingTimer)
    {
        if (!IsModularHuman(rig))
        {
            return 0f;
        }

        bool profile = view == RigView.Side;
        if (!profile && string.Equals(clip, "run", StringComparison.Ordinal))
        {
            bones[(int)VectorBoneId.Body].RotRad = 0f;
            bones[(int)VectorBoneId.Head].RotRad = 0f;
            bones[(int)VectorBoneId.Headgear].RotRad = 0f;
            for (int i = (int)VectorBoneId.Body; i <= (int)VectorBoneId.Headgear; i++)
            {
                bones[i].Dx = 0f;
            }
        }

        HeldRestStyle rest = item?.HeldRest ?? HeldRestStyle.Free;
        float restWeight = swingTimer <= 0f && IsUpright(clip, action.IsActive) ? HeldRest.Weight(in action) : 0f;
        ref BonePose front = ref bones[(int)VectorBoneId.ArmFront];
        Vector2 pivot = rig.GetBonePivot(VectorBoneId.ArmFront);
        Vector2 shoulder = profile ? ProfileNearShoulder : pivot;
        Vector2 hand = profile ? rig.SideGrip : (view == RigView.Back ? rig.NorthGrip : rig.SouthGrip);
        HeldRest.PoseArm(ref front, shoulder, hand, rest, view, restWeight);

        // The eating clip pushes its arm away from the body to make up for the pivot; about the shoulder that would lift
        // it over the face, so the arm stays on the torso and bends a little short to reach the mouth.
        if (profile && string.Equals(clip, "eat", StringComparison.Ordinal))
        {
            front.Dx = 0f;
            front.Dy = 0f;
            front.ScaleX *= EatingBend;
            front.ScaleY *= EatingBend;
        }

        // The lying clips were written for arms that turn about their pivots; turned about the shoulder they come off.
        if (profile && !IsLying(clip))
        {
            TurnAbout(ref front, pivot, shoulder);
            TurnAbout(ref bones[(int)VectorBoneId.ArmBack], rig.GetBonePivot(VectorBoneId.ArmBack), ProfileFarShoulder);
        }

        return restWeight;
    }

    /// <summary>Gets whether the held item is drawn: eating and lying, the blade would cross the face.</summary>
    internal static bool ShowsHeldItem(string clip) => !IsLying(clip) && !string.Equals(clip, "eat", StringComparison.Ordinal);

    /// <summary>Gets whether an arm's hand is above its shoulder, so the arm passes in front of the head.</summary>
    internal static bool IsRaised(CompiledVectorRig rig, ReadOnlySpan<BonePose> bones, RigView view, VectorBoneId arm, string clip)
    {
        if (view == RigView.Back || IsLying(clip))
        {
            return false;
        }

        bool near = arm == VectorBoneId.ArmFront;
        Vector2 pivot = rig.GetBonePivot(arm);
        Vector2 shoulder = view == RigView.Side ? (near ? ProfileNearShoulder : ProfileFarShoulder) : pivot;
        Vector2 hand = view == RigView.Side
            ? (near ? rig.SideGrip : new Vector2(-4.6f, -11.4f))
            : (near ? rig.SouthGrip : new Vector2(-rig.SouthGrip.X, rig.SouthGrip.Y));
        BonePose pose = bones[(int)arm];
        return Posed(hand, pivot, in pose).Y < Posed(shoulder, pivot, in pose).Y;
    }

    // A design point carried by its bone, in design space.
    private static Vector2 Posed(Vector2 local, Vector2 pivot, in BonePose pose) =>
        new ShapePlacement(pivot, in pose, Vector2.Zero, 1f, 1f).Place(local);

    // Standing and on the move, where a weapon is carried; every other clip uses the hands itself.
    private static bool IsUpright(string clip, bool acting) =>
        acting
        || string.Equals(clip, "idle", StringComparison.Ordinal)
        || string.Equals(clip, "walk", StringComparison.Ordinal)
        || string.Equals(clip, "run", StringComparison.Ordinal);

    private static bool IsLying(string clip) =>
        string.Equals(clip, "downed", StringComparison.Ordinal) || string.Equals(clip, "sleep", StringComparison.Ordinal);

    // Moves a bone so that its turn and scale happen about a joint instead of its pivot.
    private static void TurnAbout(ref BonePose bone, Vector2 pivot, Vector2 joint)
    {
        Vector2 arm = joint - pivot;
        (float sin, float cos) = MathF.SinCos(bone.RotRad);
        float x = arm.X * bone.ScaleX;
        float y = arm.Y * bone.ScaleY;
        bone.Dx += arm.X - ((x * cos) - (y * sin));
        bone.Dy += arm.Y - ((x * sin) + (y * cos));
    }
}
