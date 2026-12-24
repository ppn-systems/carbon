// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Enchanting;

namespace Carbon.Desktop.VectorArt.Rendering;

/// <summary>
/// Walks a compiled <see cref="CompiledVectorRig"/>: poses its bones and calls the painters in layer order. Allocates
/// nothing (<c>stackalloc</c> bone and vertex buffers).
/// </summary>
public static class VectorRigRenderer
{
    private const float MaxRunLeanRadians = 0.14f;

    // Where the profile arms of a modular rig hang from; their bone pivots sit at the front view's shoulders.
    private static readonly Vector2 s_profileNearShoulder = new(2f, -19.2f);
    private static readonly Vector2 s_profileFarShoulder = new(-2.2f, -19.2f);

    /// <summary>
    /// Draws a declarative articulated vector entity rig at <paramref name="footPosition"/> with directional visibility,
    /// bone keyframe evaluation, hit flash tinting, modular face/hair/skin customization, layered equipped armor,
    /// and dynamically swung held tools or weapons.
    /// </summary>
    public static void DrawEntityRig(
        GeometryBatch batch,
        CompiledVectorRig rig,
        Vector2 footPosition,
        Direction8 direction,
        string clipName,
        float timeOrNormalizedProgress,
        bool isNormalized,
        float targetHeightOverride = 0f,
        float hitFlash = 0f,
        CompiledItemVectorArt? equippedItem = null,
        ActionState action = default,
        float swingTimer = 0f,
        CharacterPalette? palette = null,
        VisualEquipmentLoadout equipment = default,
        IVectorArtLibrary? art = null,
        RigOverlay overlays = RigOverlay.None,
        float overlayTime = 0f,
        JumpVisualState jumpPose = default,
        float opacity = 1f,
        float squashY = 1f,
        float tilt = 0f,
        Vector2? extraStretch = null,
        RigPoseLayers layers = default,
        bool reduceFlashes = false)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(rig);

        float drawHeight = targetHeightOverride > 0f ? targetHeightOverride : rig.WorldHeight;
        float uniformScale = drawHeight / rig.DesignHeight;
        bool mirrorX = direction is Direction8.West or Direction8.NorthWest or Direction8.SouthWest;
        Vector2 stretch = jumpPose.IsActive ? JumpPoseCompositor.ComputeStretchScale(in jumpPose) : Vector2.One;
        if (extraStretch is Vector2 extra)
        {
            stretch *= extra;
        }
        float sx = (mirrorX ? -uniformScale : uniformScale) * stretch.X;
        float sy = uniformScale * stretch.Y * squashY;
        byte alpha = OpacityToAlpha(opacity);

        bool isNorth = direction == Direction8.North;
        bool isSide = direction is Direction8.East or Direction8.West or Direction8.SouthEast or Direction8.SouthWest or Direction8.NorthEast or Direction8.NorthWest;
        bool isSouth = !isNorth && !isSide;
        bool isModularHuman = rig.SupportsModularHuman || string.Equals(rig.Id, "base_hero", StringComparison.OrdinalIgnoreCase);
        bool hasEquippedArmor = equipment.HeadId != 0 || equipment.ChestId != 0 || equipment.LegsId != 0 || equipment.FeetId != 0;
        CharacterPalette look = palette ?? CharacterPalette.Default;

        Span<BonePose> bones = stackalloc BonePose[(int)VectorBoneId.Count];
        rig.EvaluatePose(clipName, "idle", timeOrNormalizedProgress, isNormalized, bones);
        if (layers.HasCrossFade)
        {
            Span<BonePose> from = stackalloc BonePose[(int)VectorBoneId.Count];
            CompiledVectorRig.SampleClip(layers.FromClip!, layers.FromTime, layers.FromIsNormalized, from);
            CompiledVectorRig.BlendFrom(bones, from, layers.FromWeight);
        }

        if (layers.HurtWeight > 0f)
        {
            Span<BonePose> hurt = stackalloc BonePose[(int)VectorBoneId.Count];
            if (rig.TryGetAnimation(MonsterHurtPose.ClipName, out CompiledVectorAnimation? hurtClip))
            {
                CompiledVectorRig.SampleClip(hurtClip, 0f, isNormalized: true, hurt);
            }
            else
            {
                MonsterHurtPose.WriteProceduralPose(hurt);
            }

            CompiledVectorRig.ApplyAdditive(bones, hurt, layers.HurtWeight);
        }

        bones[(int)VectorBoneId.Cape].RotRad += layers.CapeRadians;
        bones[(int)VectorBoneId.Tail].RotRad += layers.TailRadians;

        // A fast rig without a run clip leans into the motion about its feet (side views; mirrored rigs lean west).
        float lean = isSide && layers.RunLean > 0f ? layers.RunLean * MaxRunLeanRadians * (mirrorX ? 1f : -1f) : 0f;
        if (tilt + lean != 0f)
        {
            for (int b = 0; b < bones.Length; b++)
            {
                bones[b].TiltRadians = tilt + lean;
            }
        }

        if (jumpPose.IsActive)
        {
            JumpPoseCompositor.ApplyPoseOverlay(bones, in jumpPose, isSide, isNorth);
        }

        RigView view = isNorth ? RigView.Back : isSide ? RigView.Side : RigView.Front;
        HeldRestStyle rest = equippedItem is null ? HeldRestStyle.Free : HeldRest.Of(equippedItem.CategoryLabel);
        float restWeight = isModularHuman && swingTimer <= 0f && IsUpright(clipName, action.IsActive) ? HeldRest.Weight(in action) : 0f;
        if (isModularHuman)
        {
            PoseArms(rig, bones, view, clipName, rest, restWeight);
        }

        // A shoulder weapon or a sword on the back lies under the head; from behind, anything else is hidden by the body.
        bool underHead = isModularHuman && restWeight > 0.5f && HeldRest.GoesBehindHead(rest, view);
        bool behindBody = isNorth && !underHead;
        bool onBack = underHead && rest == HeldRestStyle.Sword;
        ColorRgba fist = isModularHuman && !onBack ? HitFlash.Apply(look.Skin, hitFlash) : default;
        if (behindBody && equippedItem is not null)
        {
            DrawHeld(batch, rig, equippedItem, footPosition, direction, uniformScale, mirrorX, in bones[(int)VectorBoneId.ArmFront], in action, swingTimer, in equipment, stretch, overlayTime, fist, reduceFlashes);
        }

        bool hasCape = (isModularHuman || hasEquippedArmor) && equipment.ChestId != 0;
        if (hasCape && !isNorth)
        {
            CapeRenderer.Draw(batch, rig, in bones[(int)VectorBoneId.Cape], layers.CapeRadians, footPosition, sx * rig.TorsoWidthScale, sy, view, equipment.ChestId, art, hitFlash);
        }

        ArmourStyle headStyle = ArmorFinish.StyleOf(equipment.HeadId, art);
        bool showsHead = isModularHuman && !HeadArmorPainter.HidesFaceAndHair(headStyle);
        RigOverlayPainter.DrawBehind(batch, rig, bones, footPosition, sx, sy, overlayTime, alpha, overlays);
        if (showsHead)
        {
            HairRenderer.DrawBehind(batch, rig, in bones[(int)VectorBoneId.Head], footPosition, sx, sy, view, in look, hitFlash);
        }

        RigShapePainter.DrawPassShapes(batch, rig, in bones, footPosition, sx, sy, isSouth, isSide, isNorth, capePass: !isNorth, hitFlash, look, isModularHuman, alpha);
        if (isNorth)
        {
            RigShapePainter.DrawPassShapes(batch, rig, in bones, footPosition, sx, sy, isSouth, isSide, isNorth, capePass: true, hitFlash, look, isModularHuman, alpha);
        }

        if (isModularHuman || hasEquippedArmor)
        {
            LegArmorPainter.Draw(batch, rig, in bones, footPosition, sx, sy, view, equipment, art, hitFlash, overlayTime);
            TorsoArmorPainter.Draw(batch, rig, in bones, footPosition, sx, sy, view, equipment.ChestId, art, hitFlash, equipment.ArmorFx.ChestLevel, equipment.ArmorFx.ChestGlow, overlayTime);
            if (hasCape && isNorth)
            {
                CapeRenderer.Draw(batch, rig, in bones[(int)VectorBoneId.Cape], layers.CapeRadians, footPosition, sx * rig.TorsoWidthScale, sy, view, equipment.ChestId, art, hitFlash);
            }

            if (underHead && equippedItem is not null)
            {
                DrawHeld(batch, rig, equippedItem, footPosition, direction, uniformScale, mirrorX, in bones[(int)VectorBoneId.ArmFront], in action, swingTimer, in equipment, stretch, overlayTime, fist, reduceFlashes);
            }

            if (showsHead)
            {
                ref readonly BonePose headPose = ref bones[(int)VectorBoneId.Head];
                if (!isNorth)
                {
                    FaceExpression face = FaceExpression.Of(clipName, layers.HurtWeight, overlayTime, ActorSeed(in look));
                    FaceRenderer.Draw(batch, rig, in headPose, footPosition, sx, sy, isSouth, isSide, in look, hitFlash, face);
                }

                float hairLine = equipment.HeadId == 0 ? float.NegativeInfinity : HeadArmorModels.HairLine(headStyle);
                HairRenderer.DrawOver(batch, rig, in headPose, footPosition, sx, sy, view, hairLine, in look, hitFlash);
            }

            HeadArmorPainter.Draw(batch, rig, in bones[(int)VectorBoneId.Headgear], footPosition, sx, sy, view, equipment.HeadId, art, hitFlash, equipment.ArmorFx.HeadLevel, equipment.ArmorFx.HeadGlow, overlayTime);
            EnchantGlow armorGlow = equipment.ArmorFx.Strongest;
            if (armorGlow.Lines > 0)
            {
                // Prompt #19: enchanted worn armour sends its rune motes around the body (its lit edges glow per piece).
                (float px, GraphicsQuality fx) = EffectDetail.For(batch, uniformScale);
                Vector2 bodyCenter = footPosition + new Vector2(0f, -15f * uniformScale * stretch.Y);
                EnchantAura.DrawInFront(batch, bodyCenter, armorGlow, px, new Vector2(10f * uniformScale, 5f * uniformScale), overlayTime, fx);
            }
        }

        if (!behindBody && !underHead && equippedItem is not null)
        {
            DrawHeld(batch, rig, equippedItem, footPosition, direction, uniformScale, mirrorX, in bones[(int)VectorBoneId.ArmFront], in action, swingTimer, in equipment, stretch, overlayTime, fist, reduceFlashes);
        }

        RigOverlayPainter.DrawInFront(batch, rig, bones, footPosition, sx, sy, isSide, isNorth, overlayTime, alpha, overlays);
    }

    /// <summary>
    /// Renders an entity rig auto-centered and scaled to fit cleanly inside a square/circular HUD portrait
    /// centered at <paramref name="boxCenter"/> without overflowing borders.
    /// </summary>
    public static void DrawPortraitRig(
        GeometryBatch batch,
        CompiledVectorRig rig,
        Vector2 boxCenter,
        float boxSize,
        Direction8 direction = Direction8.South,
        string clipName = "idle",
        float timeOrNormalizedProgress = 0f,
        CompiledItemVectorArt? equippedItem = null,
        CharacterPalette? palette = null,
        VisualEquipmentLoadout equipment = default,
        IVectorArtLibrary? art = null)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(rig);

        bool isNorth = direction == Direction8.North;
        bool isSide = direction is Direction8.East or Direction8.West or Direction8.SouthEast or Direction8.SouthWest or Direction8.NorthEast or Direction8.NorthWest;

        Vector4 bounds = isNorth ? rig.NorthPortraitBounds : isSide ? rig.SidePortraitBounds : rig.SouthPortraitBounds;
        float minX = bounds.X;
        float minY = bounds.Y;
        float maxX = bounds.Z;
        float maxY = bounds.W;

        float spanW = MathF.Max(10f, maxX - minX);
        float spanH = MathF.Max(10f, maxY - minY);
        float fitScale = boxSize * 0.78f / MathF.Max(spanW, spanH);
        float targetHeight = fitScale * rig.DesignHeight;
        float centerDesignX = (minX + maxX) * 0.5f;
        float centerDesignY = (minY + maxY) * 0.5f;
        Vector2 footPos = new(
            boxCenter.X - (centerDesignX * fitScale),
            boxCenter.Y - (centerDesignY * fitScale));

        DrawEntityRig(
            batch,
            rig,
            footPos,
            direction,
            clipName,
            timeOrNormalizedProgress,
            isNormalized: false,
            targetHeightOverride: targetHeight,
            hitFlash: 0f,
            equippedItem: equippedItem,
            palette: palette,
            equipment: equipment,
            art: art);
    }

    /// <summary>
    /// Draws an inventory or UI item vector icon centered at <paramref name="center"/> scaled cleanly to <paramref name="targetSize"/>.
    /// </summary>
    public static void DrawItemIcon(
        GeometryBatch batch,
        CompiledItemVectorArt item,
        Vector2 center,
        float targetSize,
        float rotationRad = 0f,
        byte alpha = 255) =>
        RigShapePainter.DrawItemIcon(batch, item, center, targetSize, rotationRad, alpha);

    // Standing and on the move, where a weapon is carried; every other clip uses the hands itself.
    private static bool IsUpright(string clip, bool acting) =>
        acting
        || string.Equals(clip, "idle", StringComparison.Ordinal)
        || string.Equals(clip, "walk", StringComparison.Ordinal)
        || string.Equals(clip, "run", StringComparison.Ordinal);

    // What the shared clips cannot say for every view of a modular rig: profile arms turn about their own shoulders, a
    // run leans forward only where forward can be seen, and the front arm carries a shoulder weapon or a staff.
    private static void PoseArms(CompiledVectorRig rig, Span<BonePose> bones, RigView view, string clip, HeldRestStyle rest, float restWeight)
    {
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

        ref BonePose front = ref bones[(int)VectorBoneId.ArmFront];
        Vector2 pivot = rig.GetBonePivot(VectorBoneId.ArmFront);
        Vector2 shoulder = profile ? s_profileNearShoulder : pivot;
        Vector2 hand = profile ? rig.SideGrip : (view == RigView.Back ? rig.NorthGrip : rig.SouthGrip);
        HeldRest.PoseArm(ref front, shoulder, hand, rest, view, restWeight);
        if (profile)
        {
            TurnAbout(ref front, pivot, shoulder);
            TurnAbout(ref bones[(int)VectorBoneId.ArmBack], rig.GetBonePivot(VectorBoneId.ArmBack), s_profileFarShoulder);
        }
    }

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

    private static void DrawHeld(
        GeometryBatch batch,
        CompiledVectorRig rig,
        CompiledItemVectorArt item,
        Vector2 footPosition,
        Direction8 direction,
        float uniformScale,
        bool mirrorX,
        in BonePose frontArm,
        in ActionState action,
        float swingTimer,
        in VisualEquipmentLoadout equipment,
        Vector2 stretch,
        float time,
        ColorRgba fist,
        bool reduceFlashes) =>
        HeldItemRenderer.Draw(batch, rig, item, footPosition, direction, uniformScale, mirrorX, in frontArm, in action, swingTimer, equipment.WeaponUpgradeLevel, stretch.X, stretch.Y, equipment.WeaponEnchantLines, time, fist, reduceFlashes);

    // The same look blinks the same way; the caller's clock already tells remote players apart.
    private static int ActorSeed(in CharacterPalette look) =>
        (look.Skin.R * 7919) + (look.Hair.R * 104729) + (look.Iris.G * 31) + (look.HairPart * 613) + look.EyeStyle;

    /// <summary>Converts a 0..1 opacity to an alpha byte; exactly 255 when fully opaque so the default path is unchanged.</summary>
    private static byte OpacityToAlpha(float opacity) =>
        opacity >= 1f ? (byte)255 : opacity <= 0f ? (byte)0 : (byte)MathF.Round(opacity * 255f);
}
