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

    /// <summary>Returns whether a rig facing <paramref name="direction"/> is drawn mirrored: the westward octants.</summary>
    public static bool IsMirrored(Direction8 direction) => direction is Direction8.West or Direction8.NorthWest or Direction8.SouthWest;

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
        bool reduceFlashes = false,
        float? heldTipAngle = null,
        HeldTip? heldTip = null,
        int heldBend = 0)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(rig);

        float drawHeight = targetHeightOverride > 0f ? targetHeightOverride : rig.WorldHeight;
        float uniformScale = drawHeight / rig.DesignHeight;
        bool mirrorX = IsMirrored(direction);
        Vector2 stretch = jumpPose.IsActive ? JumpPoseCompositor.ComputeStretchScale(in jumpPose) : Vector2.One;
        if (extraStretch is Vector2 extra)
        {
            stretch *= extra;
        }
        float sx = (mirrorX ? -uniformScale : uniformScale) * stretch.X;
        float sy = uniformScale * stretch.Y * squashY;
        byte alpha = OpacityToAlpha(opacity);

        RigView view = RigPoser.ViewOf(direction);
        bool isNorth = view == RigView.Back;
        bool isSide = view == RigView.Side;
        bool isSouth = view == RigView.Front;
        bool isModularHuman = RigPoser.IsModularHuman(rig);
        bool hasEquippedArmor = equipment.HeadId != 0 || equipment.ChestId != 0 || equipment.LegsId != 0 || equipment.FeetId != 0;
        // A villager's rig brings its own look: it wears the face and hair of a player, but poses no arms and holds nothing.
        RigLook? person = rig.Look;
        CharacterPalette look = person?.Palette ?? palette ?? CharacterPalette.Default;

        Span<BonePose> bones = stackalloc BonePose[(int)VectorBoneId.Count];
        rig.EvaluatePose(clipName, "idle", timeOrNormalizedProgress, isNormalized, bones);
        if (layers.HasCrossFade)
        {
            Span<BonePose> from = stackalloc BonePose[(int)VectorBoneId.Count];
            CompiledVectorRig.SampleClip(layers.FromClip!, layers.FromTime, layers.FromIsNormalized, from);
            CompiledVectorRig.BlendFrom(bones, from, layers.FromWeight);
        }

        if (layers.LegsClip is { } legs)
        {
            Span<BonePose> walking = stackalloc BonePose[(int)VectorBoneId.Count];
            CompiledVectorRig.SampleClip(legs, layers.LegsTime, isNormalized: false, walking);
            bones[(int)VectorBoneId.LegLeft] = walking[(int)VectorBoneId.LegLeft];
            bones[(int)VectorBoneId.LegRight] = walking[(int)VectorBoneId.LegRight];
        }

        if (layers.Upright)
        {
            for (int b = (int)VectorBoneId.Body; b <= (int)VectorBoneId.Headgear; b++)
            {
                if (b != (int)VectorBoneId.ArmBack)
                {
                    bones[b].RotRad = 0f;
                    bones[b].Dx = 0f;
                }
            }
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

        if (!RigPoser.ShowsHeldItem(clipName))
        {
            equippedItem = null;
        }

        HeldRestStyle rest = equippedItem?.HeldRest ?? HeldRestStyle.Free;
        float restWeight = RigPoser.Pose(rig, bones, view, clipName, equippedItem, in action, swingTimer);
        bool raisedFront = isModularHuman && RigPoser.IsRaised(rig, bones, view, VectorBoneId.ArmFront, clipName);
        bool raisedBack = isModularHuman && RigPoser.IsRaised(rig, bones, view, VectorBoneId.ArmBack, clipName);
        ArmLayer under = ArmLayer.Under(raisedFront, raisedBack);

        // A shoulder weapon or a sword on the back lies under the head; from behind, anything else is hidden by the body.
        // A rod stays under the head with a line out too, so that no part of it ever crosses a face.
        bool underHead = isModularHuman && ((rest == HeldRestStyle.Rod && view != RigView.Back)
            || (restWeight > 0.5f && HeldRest.GoesBehindHead(rest, view)));
        bool behindBody = isNorth && !underHead;
        bool onBack = underHead && rest == HeldRestStyle.Sword;
        ColorRgba fist = isModularHuman && !onBack ? HitFlash.Apply(look.Skin, hitFlash) : default;
        Vector2? tip = null;
        if (behindBody && equippedItem is not null)
        {
            tip = DrawHeld(batch, rig, equippedItem, footPosition, direction, uniformScale, mirrorX, in bones[(int)VectorBoneId.ArmFront], in action, swingTimer, restWeight, in equipment, stretch, overlayTime, fist, reduceFlashes, heldTipAngle, heldBend);
        }

        bool hasCape = (isModularHuman || hasEquippedArmor) && equipment.ChestId != 0;
        if (hasCape && !isNorth)
        {
            CapeRenderer.Draw(batch, rig, in bones[(int)VectorBoneId.Cape], layers.CapeRadians, footPosition, sx * rig.TorsoWidthScale, sy, view, equipment.ChestId, art, hitFlash);
        }

        ArmourStyle headStyle = ArmorFinish.StyleOf(equipment.HeadId, art);
        bool showsHead = (isModularHuman || person is not null) && !HeadArmorPainter.HidesFaceAndHair(headStyle);
        RigOverlayPainter.DrawBehind(batch, rig, bones, footPosition, sx, sy, overlayTime, alpha, overlays);
        if (showsHead)
        {
            HairRenderer.DrawBehind(batch, rig, in bones[(int)VectorBoneId.Head], footPosition, sx, sy, view, in look, hitFlash);
        }

        // A phased boss swaps its whole shape list; the Low preset keeps the palette and leaves the tagged shapes out.
        RigPhaseArt? phase = rig.ArtFor(RigOverlayPainter.PhaseOf(overlays));
        bool full = batch.MinLineThickness > 0f;
        CompiledVectorShape[] shapes;
        if (phase is not null)
        {
            shapes = full ? phase.Shapes : phase.LowShapes;
        }
        else if ((overlays & RigOverlay.AfterDark) != 0 && rig.Night is { } night)
        {
            shapes = full ? night.Shapes : night.LowShapes;
        }
        else
        {
            shapes = full ? rig.Shapes : rig.LowShapes;
        }

        // The leading root shapes are the ground shadow: flames stand on it and behind everything else.
        int ground = 0;
        while (ground < shapes.Length && shapes[ground].Bone == VectorBoneId.Root)
        {
            ground++;
        }

        RigShapePainter.DrawPassShapes(batch, rig, shapes.AsSpan(0, ground), in bones, footPosition, sx, sy, isSouth, isSide, isNorth, capePass: !isNorth, hitFlash, look, isModularHuman, alpha, overlays, under);
        RigOverlayPainter.DrawFlames(batch, rig, footPosition, sx, isSide, overlayTime, alpha, overlays);
        // A villager's headgear is kept back, to lie over the face and hair drawn below.
        bool? headgear = person is null ? null : false;
        RigShapePainter.DrawPassShapes(batch, rig, shapes.AsSpan(ground), in bones, footPosition, sx, sy, isSouth, isSide, isNorth, capePass: !isNorth, hitFlash, look, isModularHuman, alpha, overlays, under, headgear);
        if (isNorth)
        {
            RigShapePainter.DrawPassShapes(batch, rig, shapes, in bones, footPosition, sx, sy, isSouth, isSide, isNorth, capePass: true, hitFlash, look, isModularHuman, alpha, overlays, under, headgear);
        }

        if (person is { } villager)
        {
            DrawFaceAndHair(batch, rig, in bones[(int)VectorBoneId.Head], footPosition, sx, sy, view, isSouth, isSide, villager.HairLine, in look, hitFlash, FaceExpression.Of(clipName, layers.HitRemaining, overlayTime, ActorSeed(in look)));
            RigShapePainter.DrawPassShapes(batch, rig, shapes, in bones, footPosition, sx, sy, isSouth, isSide, isNorth, capePass: !isNorth, hitFlash, look, isModularHuman, alpha, overlays, under, headgear: true);
        }

        if (isModularHuman || hasEquippedArmor)
        {
            LegArmorPainter.Draw(batch, rig, in bones, footPosition, sx, sy, view, equipment, art, hitFlash, overlayTime);
            TorsoArmorPainter.Draw(batch, rig, in bones, footPosition, sx, sy, view, equipment.ChestId, art, hitFlash, equipment.ArmorFx.ChestLevel, equipment.ArmorFx.ChestGlow, overlayTime, under);
            if (hasCape && isNorth)
            {
                CapeRenderer.Draw(batch, rig, in bones[(int)VectorBoneId.Cape], layers.CapeRadians, footPosition, sx * rig.TorsoWidthScale, sy, view, equipment.ChestId, art, hitFlash);
            }

            if (underHead && equippedItem is not null)
            {
                tip = DrawHeld(batch, rig, equippedItem, footPosition, direction, uniformScale, mirrorX, in bones[(int)VectorBoneId.ArmFront], in action, swingTimer, restWeight, in equipment, stretch, overlayTime, fist, reduceFlashes, heldTipAngle, heldBend);
                if (rest == HeldRestStyle.Rod)
                {
                    // The long rod reaches past the shoulder: the head goes back over it.
                    for (int i = ground; i < shapes.Length; i++)
                    {
                        if (shapes[i].Bone is VectorBoneId.Head or VectorBoneId.Headgear)
                        {
                            RigShapePainter.DrawPassShapes(batch, rig, shapes.AsSpan(i, 1), in bones, footPosition, sx, sy, isSouth, isSide, isNorth, capePass: !isNorth, hitFlash, look, isModularHuman, alpha, overlays);
                        }
                    }
                }
            }

            if (showsHead && person is null)
            {
                float hairLine = equipment.HeadId == 0 ? float.NegativeInfinity : HeadArmorModels.HairLine(headStyle);
                DrawFaceAndHair(batch, rig, in bones[(int)VectorBoneId.Head], footPosition, sx, sy, view, isSouth, isSide, hairLine, in look, hitFlash, FaceExpression.Of(clipName, layers.HitRemaining, overlayTime, ActorSeed(in look)));
            }

            HeadArmorPainter.Draw(batch, rig, in bones[(int)VectorBoneId.Headgear], footPosition, sx, sy, view, equipment.HeadId, art, hitFlash, equipment.ArmorFx.HeadLevel, equipment.ArmorFx.HeadGlow, overlayTime);
            // A raised arm passes in front of the hair and the hat.
            if (raisedFront || raisedBack)
            {
                ArmLayer over = ArmLayer.Over(raisedFront, raisedBack);
                RigShapePainter.DrawPassShapes(batch, rig, shapes, in bones, footPosition, sx, sy, isSouth, isSide, isNorth, capePass: false, hitFlash, look, isModularHuman, alpha, overlays, over);
                TorsoArmorPainter.Draw(batch, rig, in bones, footPosition, sx, sy, view, equipment.ChestId, art, hitFlash, equipment.ArmorFx.ChestLevel, equipment.ArmorFx.ChestGlow, overlayTime, over);
            }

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
            tip = DrawHeld(batch, rig, equippedItem, footPosition, direction, uniformScale, mirrorX, in bones[(int)VectorBoneId.ArmFront], in action, swingTimer, restWeight, in equipment, stretch, overlayTime, fist, reduceFlashes, heldTipAngle, heldBend);
        }

        RigOverlayPainter.DrawInFront(batch, rig, bones, footPosition, sx, sy, isSide, isNorth, overlayTime, alpha, overlays);
        heldTip?.Position = tip;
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

    // The face (none on a head turned north) and, over it, the hair cut at the hair line.
    private static void DrawFaceAndHair(
        GeometryBatch batch,
        CompiledVectorRig rig,
        in BonePose head,
        Vector2 footPosition,
        float sx,
        float sy,
        RigView view,
        bool isSouth,
        bool isSide,
        float hairLine,
        in CharacterPalette look,
        float hitFlash,
        FaceExpression face)
    {
        if (view != RigView.Back)
        {
            FaceRenderer.Draw(batch, rig, in head, footPosition, sx, sy, isSouth, isSide, in look, hitFlash, face);
        }

        HairRenderer.DrawOver(batch, rig, in head, footPosition, sx, sy, view, hairLine, in look, hitFlash);
    }

    private static Vector2? DrawHeld(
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
        float restWeight,
        in VisualEquipmentLoadout equipment,
        Vector2 stretch,
        float time,
        ColorRgba fist,
        bool reduceFlashes,
        float? tipAngle,
        int bend) =>
        HeldItemRenderer.Draw(batch, rig, item, footPosition, direction, uniformScale, mirrorX, in frontArm, in action, swingTimer, restWeight, equipment.WeaponUpgradeLevel, stretch.X, stretch.Y, equipment.WeaponEnchantLines, time, fist, reduceFlashes, tipAngle, bend);

    // The same look blinks the same way; the caller's clock already tells remote players apart.
    private static int ActorSeed(in CharacterPalette look) =>
        (look.Skin.R * 7919) + (look.Hair.R * 104729) + (look.Iris.G * 31) + (look.HairPart * 613) + look.EyeStyle;

    /// <summary>Converts a 0..1 opacity to an alpha byte; exactly 255 when fully opaque so the default path is unchanged.</summary>
    private static byte OpacityToAlpha(float opacity) =>
        opacity >= 1f ? (byte)255 : opacity <= 0f ? (byte)0 : (byte)MathF.Round(opacity * 255f);
}
