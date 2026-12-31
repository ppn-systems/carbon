// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Animation.Motion;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;

namespace Carbon.Desktop.VectorArt.Characters.Equipment;

/// <summary>
/// The pure pose step for a held item: where the front hand is, how the item sits in it through each attack style, and
/// the bow string and staff focus drawn on top. No drawing; <see cref="VectorRigRenderer"/> and the weapon trail
/// consume the results (<c>docs/art/combat-animation.md</c> §3.3, §3.5).
/// </summary>
internal static class EquippedItemPose
{
    /// <summary>
    /// Places a held item in the front hand: where the hand is, the item's centre, rotation and scale. Shared by the item
    /// drawing and the weapon trail, which samples it along the swing (<c>docs/art/combat-animation.md</c> §3.5).
    /// </summary>
    /// <param name="rig">Character rig.</param>
    /// <param name="item">Held item art.</param>
    /// <param name="footPos">Foot position in world units.</param>
    /// <param name="dir8">Facing.</param>
    /// <param name="uniformScale">Rig scale.</param>
    /// <param name="mirrorX">Whether the rig is mirrored (facing west).</param>
    /// <param name="frontArmPose">Evaluated front-arm bone.</param>
    /// <param name="action">Active action.</param>
    /// <param name="swingTimer">Swing seconds when no action is active.</param>
    /// <param name="restWeight">How much of the rest pose applies, as the poser gave it.</param>
    /// <param name="stretchX">Horizontal squash-and-stretch multiplier.</param>
    /// <param name="stretchY">Vertical squash-and-stretch multiplier.</param>
    /// <param name="tipAngle">Screen angle the tip must point, in radians; <see langword="null"/> leaves it to the hand.</param>
    /// <returns>The held item pose.</returns>
    public static HeldItemPose Compute(
        CompiledVectorRig rig,
        CompiledItemVectorArt item,
        Vector2 footPos,
        Direction8 dir8,
        float uniformScale,
        bool mirrorX,
        in BonePose frontArmPose,
        in ActionState action,
        float swingTimer,
        float restWeight,
        float stretchX = 1f,
        float stretchY = 1f,
        float? tipAngle = null)
    {
        Vector2 handWorld = Hand(rig, footPos, dir8, uniformScale, mirrorX, in frontArmPose, stretchX, stretchY);

        Vector2 dirVec = action.IsActive && action.AimDirection.LengthSquared() > 1e-4f
            ? action.AimDirection
            : dir8.ToVector();
        float aimRad = MathF.Atan2(dirVec.Y, dirVec.X);
        float baseItemRot = aimRad + (MathF.PI * 0.25f);
        float armFollowRot = mirrorX ? -frontArmPose.RotRad : frontArmPose.RotRad;
        float swingOffset;
        float thrustFactor = 0f;
        HeroAttackStyle style = action.IsActive ? HeroAttackTiming.StyleOf(action.Kind, action.ComboStep) : HeroAttackStyle.None;
        ReadOnlySpan<float> wristKeys = HeroAttackPose.ClipName(style, action.Kind) is string attackClip && rig.TryGetAnimation(attackClip, out CompiledVectorAnimation? attackAnim)
            ? attackAnim.WristKeys
            : default;
        float wristDeg = HeroAttackPose.WristDegrees(style, wristKeys, action.Progress, out float swingWeight);

        // What the item returns to and leaves from: its kind's rest pose, or for the rest its own angle in the hand.
        HeldRestStyle rest = item.HeldRest;
        RigView view = RigPoser.ViewOf(dir8 == Direction8.North, dir8 is not (Direction8.North or Direction8.South));
        float restOffset = item.RestAngleRad + armFollowRot;
        // Lying or swimming, the hands are busy: the item simply goes where the arm goes.
        if (rest != HeldRestStyle.Free && (action.IsActive || restWeight > 0f))
        {
            // A carried item keeps its angle while the arm under it swings, so it stays clear of the body.
            restOffset = WrapAngle(HeldRest.Rotation(rest, view, mirrorX) - baseItemRot);
        }

        if (rest == HeldRestStyle.Sword && view == RigView.Back && swingTimer <= 0f)
        {
            Vector2 back = footPos + new Vector2(HeldRest.BackGrip.X * uniformScale * stretchX, HeldRest.BackGrip.Y * uniformScale * stretchY);
            handWorld = Vector2.Lerp(handWorld, back, restWeight);
        }

        if (wristKeys.Length == HeroAttackPose.WristKeyCount)
        {
            // The item is locked to the hand: its tip points along the arm turned by the wrist curve (rig space, mirrored
            // with the rig), blended from the rest pose around the swing (docs/art/combat-animation.md §3.3).
            float tipRig = (MathF.PI * 0.5f) + frontArmPose.RotRad + (wristDeg * (MathF.PI / 180f));
            float tipWorld = mirrorX ? MathF.PI - tipRig : tipRig;
            float swingRot = tipWorld + (MathF.PI * 0.25f) - baseItemRot;
            swingOffset = restOffset + (WrapAngle(swingRot - restOffset) * swingWeight);
        }
        else if (action.IsActive && style == HeroAttackStyle.BowShot)
        {
            // Bow: held at the aim; a small recoil kick at release (start of the active window).
            HeroAttackTiming bow = HeroAttackTiming.For(style);
            float sinceRelease = action.Progress - bow.ContactFraction;
            float kick = sinceRelease >= 0f ? MathF.Exp(-sinceRelease * 18f) * 0.22f : 0f;
            swingOffset = -0.35f - kick;
            swingOffset += WrapAngle(restOffset - swingOffset) * restWeight;
        }
        else if (action.IsActive && ActPicture.IsAct(action.Kind))
        {
            swingOffset = ActToolAngle.Of(action.Kind, action.Progress, frontArmPose.RotRad, mirrorX, action.Mends) - baseItemRot;
        }
        else if (action.IsActive)
        {
            float p = action.Progress;
            if (action.Kind == ActionAnimationKind.SpinSlash)
            {
                swingOffset = (action.ComboStep & 1) == 0
                    ? EvaluateSwingArc(p, -1.35f, 1.28f, out thrustFactor)
                    : EvaluateSwingArc(p, 1.35f, -1.28f, out thrustFactor);
            }
            else
            {
                // A held material or piece of gear rides in the punching hand; other actions hold the item at the aim.
                swingOffset = action.Kind == ActionAnimationKind.Punch ? item.RestAngleRad + armFollowRot : 0f;
            }
        }
        else if (swingTimer > 0f)
        {
            float p = 1f - Math.Clamp(swingTimer / 0.24f, 0f, 1f);
            swingOffset = EvaluateSwingArc(p, -1.30f, 1.20f, out thrustFactor);
        }
        else
        {
            swingOffset = restOffset;
        }

        handWorld += dirVec * (thrustFactor * 4.5f * uniformScale);

        // Whoever aims the item itself (a rod over the water) says where its tip points; item art points up and right.
        float totalRot = tipAngle is { } aimed ? aimed + (MathF.PI * 0.25f) : baseItemRot + swingOffset;
        float itemScale = uniformScale * item.WorldScale * 0.9f;
        Vector2 rotatedGrip = RigTilt.Rotate(item.GripPoint * itemScale, totalRot);
        float wound = view == RigView.Side && RigPoser.WindsUp(in action) ? RigPoser.WoundReach(rig, in frontArmPose) : 0f;
        float slide = ((HeldRest.Slide(rest, view) * restWeight) + wound) * uniformScale;
        Vector2 along = RigTilt.Rotate(new Vector2(slide, 0f), totalRot - (MathF.PI * 0.25f));
        return new HeldItemPose(handWorld, handWorld - rotatedGrip + along, totalRot, itemScale);
    }

    /// <summary>Gets the world position of the front hand (the weapon grip) for an evaluated front-arm bone.</summary>
    /// <param name="rig">Character rig.</param>
    /// <param name="footPos">Foot position in world units.</param>
    /// <param name="dir8">Facing.</param>
    /// <param name="uniformScale">Rig scale.</param>
    /// <param name="mirrorX">Whether the rig is mirrored (facing west).</param>
    /// <param name="frontArmPose">Evaluated front-arm bone.</param>
    /// <param name="stretchX">Horizontal squash-and-stretch multiplier.</param>
    /// <param name="stretchY">Vertical squash-and-stretch multiplier.</param>
    /// <returns>Hand position.</returns>
    public static Vector2 Hand(
        CompiledVectorRig rig,
        Vector2 footPos,
        Direction8 dir8,
        float uniformScale,
        bool mirrorX,
        in BonePose frontArmPose,
        float stretchX = 1f,
        float stretchY = 1f)
    {
        Vector2 baseGrip = dir8 == Direction8.North
            ? rig.NorthGrip
            : (dir8 == Direction8.South ? rig.SouthGrip : rig.SideGrip);
        Vector2 armPivot = rig.GetBonePivot(VectorBoneId.ArmFront);
        Vector2 gripRel = new(
            (baseGrip.X - armPivot.X) * frontArmPose.ScaleX,
            (baseGrip.Y - armPivot.Y) * frontArmPose.ScaleY);
        Vector2 rotatedRel = RigTilt.Rotate(gripRel, frontArmPose.RotRad);
        float handLocalX = armPivot.X + rotatedRel.X + frontArmPose.Dx;
        float handLocalY = armPivot.Y + rotatedRel.Y + frontArmPose.Dy;
        return new Vector2(
            footPos.X + (handLocalX * (mirrorX ? -uniformScale : uniformScale) * stretchX),
            footPos.Y + (handLocalY * uniformScale * stretchY));
    }

    /// <summary>
    /// Gets the bow string while a bow shot draws: pulled to the apex, held, then snapped forward at release (the arrow
    /// leaves with the server's shot). <see langword="false"/> outside the draw.
    /// </summary>
    /// <param name="action">Active action.</param>
    /// <param name="held">The bow's pose this frame.</param>
    /// <param name="bowString">The string and arrow.</param>
    /// <returns>Whether the string is drawn.</returns>
    public static bool TryBowString(in ActionState action, in HeldItemPose held, out BowStringPose bowString)
    {
        HeroAttackTiming bowTiming = HeroAttackTiming.For(HeroAttackStyle.BowShot);
        if (!action.IsActive || action.Kind != ActionAnimationKind.BowShot || action.Progress >= bowTiming.ContactFraction)
        {
            bowString = default;
            return false;
        }

        float apex = HeroAttackPose.ApexShareOfAnticipation * bowTiming.ContactFraction;
        float drawFrac = KeyframeEasing.Apply(KeyframeEase.InOut, Math.Clamp(action.Progress / apex, 0f, 1f));
        float pullDist = 4.6f * drawFrac;
        bowString = new BowStringPose(
            held.Center + RigTilt.Rotate(new Vector2(-3.2f, -8.2f) * held.Scale, held.Rotation),
            held.Center + RigTilt.Rotate(new Vector2(-3.2f, 8.2f) * held.Scale, held.Rotation),
            held.Center + RigTilt.Rotate(new Vector2(-3.2f - pullDist, 0f) * held.Scale, held.Rotation),
            held.Center + RigTilt.Rotate(new Vector2(9.2f - (pullDist * 0.35f), 0f) * held.Scale, held.Rotation));
        return true;
    }

    /// <summary>Gets the pulsing focus ring at the staff head during a staff cast; <see langword="false"/> otherwise.</summary>
    /// <param name="action">Active action.</param>
    /// <param name="held">The staff's pose this frame.</param>
    /// <param name="focus">The ring.</param>
    /// <returns>Whether the ring is drawn.</returns>
    public static bool TryStaffFocus(in ActionState action, in HeldItemPose held, out StaffFocusPose focus)
    {
        if (!action.IsActive || action.Kind != ActionAnimationKind.StaffCast)
        {
            focus = default;
            return false;
        }

        float pulse = MathF.Sin(action.Progress * MathF.PI);
        focus = new StaffFocusPose(
            held.Center + RigTilt.Rotate(new Vector2(6.2f, -6.2f) * held.Scale, held.Rotation),
            (4.8f + (pulse * 5.2f)) * held.Scale,
            (2.4f + (pulse * 1.8f)) * held.Scale,
            (byte)Math.Clamp((int)(pulse * 220f), 40, 220));
        return true;
    }

    private static float WrapAngle(float radians)
    {
        float a = radians % (2f * MathF.PI);
        return a > MathF.PI ? a - (2f * MathF.PI) : a < -MathF.PI ? a + (2f * MathF.PI) : a;
    }

    private static float EvaluateSwingArc(float progress, float windupRad, float strikeRad, out float thrustFactor)
    {
        float p = Math.Clamp(progress, 0f, 1f);
        if (p < 0.24f)
        {
            float k = p / 0.24f;
            float easeOut = 1f - ((1f - k) * (1f - k));
            thrustFactor = -0.22f * easeOut;
            return windupRad * (0.45f + (0.55f * easeOut));
        }

        if (p < 0.56f)
        {
            float t = (p - 0.24f) / 0.32f;
            float snap = 1f - MathF.Pow(1f - t, 3f);
            thrustFactor = MathF.Sin(t * MathF.PI);
            return windupRad + ((strikeRad - windupRad) * snap);
        }

        float rec = (p - 0.56f) / 0.44f;
        float decay = 1f - ((1f - rec) * (1f - rec));
        thrustFactor = (1f - decay) * 0.25f;
        return strikeRad * (1f - (0.35f * decay));
    }
}
