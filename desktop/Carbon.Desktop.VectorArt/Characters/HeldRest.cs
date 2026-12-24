// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.VectorArt.Animation;

namespace Carbon.Desktop.VectorArt.Characters;

/// <summary>
/// The rest pose of a held item: how its kind is carried, where the front hand is for it and at which angle it sits. An
/// attack blends out of it in <see cref="BlendSeconds"/>; contact frames and timing are the attack's own.
/// </summary>
internal static class HeldRest
{
    internal const float BlendSeconds = 0.04f;

    // A shortened front arm reads as bent; shorter than this its sleeve and pauldron would shrink away.
    private const float ShortestArm = 0.5f;

    private const float Degrees = MathF.PI / 180f;

    /// <summary>Where a sword lies on the back, in design units.</summary>
    internal static readonly Vector2 BackGrip = new(4f, -12f);

    internal static HeldRestStyle Of(string categoryLabel)
    {
        if (string.Equals(categoryLabel, "Melee Weapon", StringComparison.Ordinal))
        {
            return HeldRestStyle.Sword;
        }

        if (string.Equals(categoryLabel, "Ranged Bow", StringComparison.Ordinal))
        {
            return HeldRestStyle.Bow;
        }

        if (categoryLabel.EndsWith("Staff", StringComparison.Ordinal))
        {
            return HeldRestStyle.Staff;
        }

        return categoryLabel.EndsWith("Pickaxe", StringComparison.Ordinal)
            || (categoryLabel.EndsWith("Tool", StringComparison.Ordinal) && !string.Equals(categoryLabel, "Fishing Tool", StringComparison.Ordinal))
            || string.Equals(categoryLabel, "Heavy Weapon", StringComparison.Ordinal)
            ? HeldRestStyle.Shoulder
            : HeldRestStyle.Free;
    }

    /// <summary>Gets how much of the rest pose is left: all of it without an action, none 40 ms into one.</summary>
    internal static float Weight(in ActionState action) => action.IsActive
        ? 1f - Math.Clamp((action.DurationSeconds - action.RemainingSeconds) / BlendSeconds, 0f, 1f)
        : 1f;

    /// <summary>Gets whether the item is drawn under the head: on the shoulder, or a sword on the back.</summary>
    internal static bool GoesBehindHead(HeldRestStyle style, RigView view) =>
        style == HeldRestStyle.Shoulder || (style == HeldRestStyle.Sword && view == RigView.Back);

    /// <summary>Gets the item's rotation at rest, in radians, for a rig facing east (or <paramref name="mirrored"/>).</summary>
    internal static float Rotation(HeldRestStyle style, RigView view, bool mirrored)
    {
        if (style == HeldRestStyle.Bow)
        {
            float tilt = 12f * Degrees;
            return mirrored ? -tilt : tilt;
        }

        // The angle of the blade, the head or the staff above the ground line; item art points up and right by 45 degrees.
        bool front = view == RigView.Front;
        float tip = style switch
        {
            HeldRestStyle.Sword => front ? -62f : -118f,
            HeldRestStyle.Shoulder => front ? -66f : -142f,
            HeldRestStyle.Free or HeldRestStyle.Staff or HeldRestStyle.Bow or _ => -90f,
        };
        if (mirrored)
        {
            tip = 180f - tip;
        }

        return (tip + 45f) * Degrees;
    }

    /// <summary>Turns and shortens the front arm so that its hand carries a shoulder weapon or a staff.</summary>
    /// <param name="arm">The front arm's evaluated pose.</param>
    /// <param name="shoulder">The joint the arm turns about, in design units.</param>
    /// <param name="hand">The hanging hand, in design units.</param>
    /// <param name="style">How the item is carried.</param>
    /// <param name="view">The view.</param>
    /// <param name="weight">How much of the rest pose applies.</param>
    internal static void PoseArm(ref BonePose arm, Vector2 shoulder, Vector2 hand, HeldRestStyle style, RigView view, float weight)
    {
        if (style is not (HeldRestStyle.Shoulder or HeldRestStyle.Staff) || weight <= 0f)
        {
            return;
        }

        float height = style == HeldRestStyle.Shoulder ? -16.5f : -15f;
        Vector2 target = new(view == RigView.Side ? 5f : 8.4f, height);
        Vector2 to = target - shoulder;
        Vector2 from = hand - shoulder;
        float length = MathF.Max(ShortestArm, MathF.Min(1f, to.Length() / MathF.Max(0.1f, from.Length())));
        float turn = MathF.Atan2(to.Y, to.X) - MathF.Atan2(from.Y, from.X);
        arm.RotRad = float.Lerp(arm.RotRad, turn, weight);
        arm.ScaleX = float.Lerp(arm.ScaleX, length, weight);
        arm.ScaleY = float.Lerp(arm.ScaleY, length, weight);
    }
}
