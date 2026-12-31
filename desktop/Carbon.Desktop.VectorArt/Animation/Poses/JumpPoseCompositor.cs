// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Compiled.Rigs;

namespace Carbon.Desktop.VectorArt.Animation.Poses;

/// <summary>
/// Applies procedural squash-and-stretch and articulated airborne/landing bone overlays onto evaluated rig poses.
/// Keeps allocations at zero and preserves combat arm swings cleanly.
/// </summary>
internal static class JumpPoseCompositor
{
    /// <summary>
    /// Computes volume-preserving root scale multipliers (<c>X = width</c>, <c>Y = height</c>) anchored at foot level.
    /// </summary>
    public static Vector2 ComputeStretchScale(in JumpVisualState state)
    {
        if (!state.IsActive)
        {
            return Vector2.One;
        }

        float air = Math.Clamp(state.HeightRatio, 0f, 1.25f);
        float riseStretch = Math.Clamp(state.VerticalVelocityNorm, 0f, 1f) * (1f - (air * 0.45f));
        float fallStretch = Math.Clamp(-state.VerticalVelocityNorm, 0f, 1f) * 0.55f * MathF.Min(1f, air * 1.6f);
        float stretchY = Math.Clamp(
            1f + (0.13f * riseStretch) + (0.07f * fallStretch) - (0.18f * state.LandingSquash),
            0.78f,
            1.16f);
        float stretchX = Math.Clamp(1f / MathF.Sqrt(stretchY), 0.90f, 1.15f);
        return new Vector2(stretchX, stretchY);
    }

    /// <summary>
    /// Overlays athletic airborne tuck/extension, cape air-drag billow, and landing knee cushion onto <paramref name="bones"/>.
    /// </summary>
    public static void ApplyPoseOverlay(Span<BonePose> bones, in JumpVisualState state, bool isSide, bool isNorth)
    {
        if (!state.IsActive || bones.Length < (int)VectorBoneId.Count)
        {
            return;
        }

        float air = Math.Clamp(state.HeightRatio, 0f, 1.25f);
        float tuck = MathF.Sqrt(air);
        float vel = Math.Clamp(state.VerticalVelocityNorm, -1f, 1f);
        float squash = Math.Clamp(state.LandingSquash, 0f, 1f);

        // Legs tuck smoothly up into the body during ascent/apex, reach down slightly for touchdown, and widen on impact.
        ref BonePose legL = ref bones[(int)VectorBoneId.LegLeft];
        ref BonePose legR = ref bones[(int)VectorBoneId.LegRight];
        float legLift = -1.75f * tuck;
        float legSquashY = 0.35f * squash;
        float legCompress = 1f - (0.15f * tuck) - (0.08f * squash);
        legL.Dy += legLift + legSquashY;
        legR.Dy += legLift + legSquashY;
        legL.ScaleY *= legCompress;
        legR.ScaleY *= legCompress;
        legL.ScaleX *= 1f + (0.09f * squash);
        legR.ScaleX *= 1f + (0.09f * squash);

        float strideRot = (isSide ? 0.34f : 0.16f) * tuck * vel;
        legL.RotRad += strideRot;
        legR.RotRad -= strideRot;
        float strideDx = (isSide ? 0.95f : 0.35f) * tuck;
        legL.Dx += strideDx * (0.4f + (0.6f * vel));
        legR.Dx -= strideDx * (0.4f + (0.6f * vel));
        legL.Dx -= 0.55f * squash;
        legR.Dx += 0.55f * squash;

        // Torso & head poise: light aerodynamic tilt in flight, cushion dip on landing.
        ref BonePose body = ref bones[(int)VectorBoneId.Body];
        ref BonePose head = ref bones[(int)VectorBoneId.Head];
        ref BonePose headgear = ref bones[(int)VectorBoneId.Headgear];
        float bodyDip = (-0.45f * tuck) + (1.25f * squash);
        body.Dy += bodyDip;
        head.Dy += (-0.55f * tuck) + (1.55f * squash);
        headgear.Dy += (-0.55f * tuck) + (1.55f * squash);

        if (!state.SuppressArmPose)
        {
            if (isSide)
            {
                body.RotRad += 0.08f * MathF.Abs(vel) * tuck;
                head.RotRad += (0.05f * vel * tuck) + (0.06f * squash);
                headgear.RotRad += (0.05f * vel * tuck) + (0.06f * squash);
            }
            else
            {
                head.Dy -= isNorth ? 0f : 0.25f * vel * tuck;
            }

            // Keep arms anchored cleanly below the jawline; flare backward/forward slightly without clipping the face.
            ref BonePose armBack = ref bones[(int)VectorBoneId.ArmBack];
            ref BonePose armFront = ref bones[(int)VectorBoneId.ArmFront];
            armBack.Dy += (-0.15f * tuck) + (1.05f * squash);
            armFront.Dy += (0.15f * tuck) + (1.05f * squash);
            if (isSide)
            {
                armBack.RotRad += 0.28f * tuck;
                armFront.RotRad -= 0.14f * tuck;
            }
            else
            {
                armBack.Dx -= 0.35f * tuck;
                armFront.Dx += 0.35f * tuck;
                armBack.RotRad += 0.22f * tuck;
                armFront.RotRad -= 0.22f * tuck;
            }
        }

        // Cape & tail trail opposite to vertical velocity so flight momentum reads cleanly.
        ref BonePose cape = ref bones[(int)VectorBoneId.Cape];
        float risingDrag = Math.Clamp(vel, 0f, 1f) * air;
        float fallingBillow = Math.Clamp(-vel, 0f, 1f) * air;
        cape.Dy += (1.15f * risingDrag) - (1.25f * fallingBillow) + (0.90f * squash);
        cape.ScaleY *= 1f + (0.15f * air);
        cape.ScaleX *= 1f + (0.16f * fallingBillow) + (0.08f * air);
        cape.RotRad += (isSide ? -0.22f : 0.08f) * air * (vel >= 0f ? 0.6f : 1.1f);

        ref BonePose tail = ref bones[(int)VectorBoneId.Tail];
        tail.RotRad += 0.35f * vel * tuck;
        tail.Dy += (0.8f * risingDrag) - (0.8f * fallingBillow);
    }
}
