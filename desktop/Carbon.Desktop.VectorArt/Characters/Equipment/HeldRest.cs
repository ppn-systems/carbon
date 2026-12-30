// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.VectorArt.Animation;

namespace Carbon.Desktop.VectorArt.Characters.Equipment;

/// <summary>
/// The rest pose of a held item: where the front hand is for it and at which angle it sits. An
/// attack blends out of it in <see cref="BlendSeconds"/>; contact frames and timing are the attack's own.
/// </summary>
internal static class HeldRest
{
    internal const float BlendSeconds = 0.04f;

    // A shortened front arm reads as bent; shorter than this its sleeve and pauldron would shrink away.
    private const float ShortestArm = 0.5f;

    private const float Degrees = MathF.PI / 180f;

    // A sword hand in profile is held out in front of the body and keeps a part of the walking swing.
    private const float SwordSwingKept = 0.4f;

    private const float ShoulderSlide = 4f;

    private static readonly Vector2 s_swordHand = new(6.8f, -12.4f);

    /// <summary>Where a sword lies on the back, in design units.</summary>
    internal static readonly Vector2 BackGrip = new(4f, -12f);

    /// <summary>Gets how much of the rest pose is left: all of it without an action, none 40 ms into one.</summary>
    internal static float Weight(in ActionState action) => action.IsActive
        ? 1f - Math.Clamp((action.DurationSeconds - action.RemainingSeconds) / BlendSeconds, 0f, 1f)
        : 1f;

    /// <summary>
    /// Gets whether the item is drawn under the head: at rest (more than half of the pose left) on the shoulder or a sword
    /// on the back, and a rod seen from the front or the side always, so that no part of it crosses a face.
    /// </summary>
    internal static bool LiesUnderHead(HeldRestStyle style, RigView view, float restWeight) =>
        (style == HeldRestStyle.Rod && view != RigView.Back)
        || (restWeight > 0.5f && (style is HeldRestStyle.Shoulder or HeldRestStyle.Rod || (style == HeldRestStyle.Sword && view == RigView.Back)));

    /// <summary>Gets the item's rotation at rest, in radians, for a rig facing east (or <paramref name="mirrored"/>).</summary>
    internal static float Rotation(HeldRestStyle style, RigView view, bool mirrored)
    {
        if (style == HeldRestStyle.Bow)
        {
            float tilt = 12f * Degrees;
            return mirrored ? -tilt : tilt;
        }

        // The angle of the blade, the head or the staff above the ground line; item art points up and right by 45 degrees.
        // A tool on the shoulder lies flat enough in profile for its head to show behind the back, under the hair; seen from
        // the front or from behind it stands beside the head.
        bool front = view == RigView.Front;
        float tip = style switch
        {
            // Up and forward, clear of the body; on the back when seen from behind.
            HeldRestStyle.Sword => view == RigView.Back ? -118f : -62f,
            HeldRestStyle.Shoulder => view == RigView.Side ? -160f : -66f,
            HeldRestStyle.Rod => front ? -56f : view == RigView.Back ? -124f : -128f,
            HeldRestStyle.Free or HeldRestStyle.Staff or HeldRestStyle.Bow or _ => -90f,
        };
        if (mirrored)
        {
            tip = 180f - tip;
        }

        return (tip + 45f) * Degrees;
    }

    /// <summary>
    /// Gets how far, in design units, the item at rest slides out along itself past the hand: a tool in profile is held
    /// nearer the end of its handle, so that its head clears the hair.
    /// </summary>
    internal static float Slide(HeldRestStyle style, RigView view) =>
        style == HeldRestStyle.Shoulder && view == RigView.Side ? ShoulderSlide : 0f;

    /// <summary>Turns, and for a shoulder weapon or a staff shortens, the front arm so that its hand carries the item.</summary>
    /// <param name="arm">The front arm's evaluated pose.</param>
    /// <param name="shoulder">The joint the arm turns about, in design units.</param>
    /// <param name="hand">The hanging hand, in design units.</param>
    /// <param name="style">How the item is carried.</param>
    /// <param name="view">The view.</param>
    /// <param name="weight">How much of the rest pose applies.</param>
    internal static void PoseArm(ref BonePose arm, Vector2 shoulder, Vector2 hand, HeldRestStyle style, RigView view, float weight)
    {
        if (style == HeldRestStyle.Sword && view == RigView.Side && weight > 0f)
        {
            float forward = Angle(s_swordHand - shoulder) - Angle(hand - shoulder);
            arm.RotRad = float.Lerp(arm.RotRad, forward + (arm.RotRad * SwordSwingKept), weight);
            return;
        }

        if (style is not (HeldRestStyle.Shoulder or HeldRestStyle.Staff or HeldRestStyle.Rod) || weight <= 0f)
        {
            return;
        }

        float height = style == HeldRestStyle.Shoulder ? -16.5f : style == HeldRestStyle.Rod ? -15.5f : -15f;
        Vector2 target = new(view == RigView.Side ? 5f : 8.4f, height);
        Vector2 to = target - shoulder;
        Vector2 from = hand - shoulder;
        float length = MathF.Max(ShortestArm, MathF.Min(1f, to.Length() / MathF.Max(0.1f, from.Length())));
        float turn = Angle(to) - Angle(from);
        arm.RotRad = float.Lerp(arm.RotRad, turn, weight);
        arm.ScaleX = float.Lerp(arm.ScaleX, length, weight);
        arm.ScaleY = float.Lerp(arm.ScaleY, length, weight);
    }

    private static float Angle(Vector2 v) => MathF.Atan2(v.Y, v.X);
}
