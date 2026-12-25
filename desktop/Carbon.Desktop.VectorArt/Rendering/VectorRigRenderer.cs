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
        bool reduceFlashes = false)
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

        // If North-facing, draw item behind torso first; render non-cape shapes, then promote Cape back shapes on top of torso.
        if (isNorth && equippedItem is not null)
        {
            HeldItemRenderer.Draw(batch, rig, equippedItem, footPosition, direction, uniformScale, mirrorX, in bones[(int)VectorBoneId.ArmFront], action, swingTimer, equipment.WeaponUpgradeLevel, stretch.X, stretch.Y, equipment.WeaponEnchantLines, overlayTime, reduceFlashes);
        }

        if ((isModularHuman || hasEquippedArmor) && !isNorth && equipment.ChestId != 0)
        {
            CapeRenderer.Draw(batch, rig, in bones[(int)VectorBoneId.Cape], footPosition, sx * rig.TorsoWidthScale, sy, isNorth: false, equipment.ChestId, art, hitFlash);
        }

        RigOverlayPainter.DrawBehind(batch, rig, bones, footPosition, sx, sy, overlayTime, alpha, overlays);

        // A phased boss swaps its whole shape list; the Low preset keeps the palette and leaves the tagged shapes out.
        RigPhaseArt? phase = rig.ArtFor(RigOverlayPainter.PhaseOf(overlays));
        CompiledVectorShape[] shapes = phase is null ? rig.Shapes : batch.MinLineThickness > 0f ? phase.Shapes : phase.LowShapes;

        // The leading root shapes are the ground shadow: flames stand on it and behind everything else.
        int ground = 0;
        while (ground < shapes.Length && shapes[ground].Bone == VectorBoneId.Root)
        {
            ground++;
        }

        RigShapePainter.DrawPassShapes(batch, rig, shapes.AsSpan(0, ground), in bones, footPosition, sx, sy, isSouth, isSide, isNorth, capePass: !isNorth, hitFlash, look, isModularHuman, alpha, overlays);
        RigOverlayPainter.DrawFlames(batch, rig, footPosition, sx, isSide, overlayTime, alpha, overlays);
        RigShapePainter.DrawPassShapes(batch, rig, shapes.AsSpan(ground), in bones, footPosition, sx, sy, isSouth, isSide, isNorth, capePass: !isNorth, hitFlash, look, isModularHuman, alpha, overlays);
        if (isNorth)
        {
            RigShapePainter.DrawPassShapes(batch, rig, shapes, in bones, footPosition, sx, sy, isSouth, isSide, isNorth, capePass: true, hitFlash, look, isModularHuman, alpha, overlays);
        }

        if (isModularHuman || hasEquippedArmor)
        {
            LegArmorPainter.Draw(batch, rig, in bones, footPosition, sx, sy, isNorth, isSide, equipment, art, hitFlash, overlayTime);
            TorsoArmorPainter.Draw(batch, rig, in bones, footPosition, sx, sy, isNorth, isSide, equipment.ChestId, art, hitFlash, equipment.ArmorFx.ChestLevel, equipment.ArmorFx.ChestGlow, overlayTime);
            if (isNorth && equipment.ChestId != 0)
            {
                CapeRenderer.Draw(batch, rig, in bones[(int)VectorBoneId.Cape], footPosition, sx * rig.TorsoWidthScale, sy, isNorth: true, equipment.ChestId, art, hitFlash);
            }

            if (isModularHuman && !HeadArmorPainter.HidesFaceAndHair(equipment.HeadId))
            {
                ref readonly BonePose headPose = ref bones[(int)VectorBoneId.Head];
                if (!isNorth)
                {
                    FaceRenderer.Draw(batch, rig, in headPose, footPosition, sx, sy, isSouth, isSide, in look, hitFlash);
                }

                HairRenderer.Draw(batch, rig, in headPose, footPosition, sx, sy, isSouth, isSide, isNorth, in look, hitFlash);
            }

            HeadArmorPainter.Draw(batch, rig, in bones[(int)VectorBoneId.Headgear], footPosition, sx, sy, isSouth, isNorth, equipment.HeadId, art, hitFlash, equipment.ArmorFx.HeadLevel, equipment.ArmorFx.HeadGlow, overlayTime);
            EnchantGlow armorGlow = equipment.ArmorFx.Strongest;
            if (armorGlow.Lines > 0)
            {
                // Prompt #19: enchanted worn armour sends its rune motes around the body (outlines are drawn per piece).
                (float px, GraphicsQuality fx) = EffectDetail.For(batch, uniformScale);
                Vector2 bodyCenter = footPosition + new Vector2(0f, -15f * uniformScale * stretch.Y);
                EnchantAura.DrawInFront(batch, bodyCenter, armorGlow, px, new Vector2(10f * uniformScale, 5f * uniformScale), overlayTime, fx);
            }
        }

        if (!isNorth && equippedItem is not null)
        {
            HeldItemRenderer.Draw(batch, rig, equippedItem, footPosition, direction, uniformScale, mirrorX, in bones[(int)VectorBoneId.ArmFront], action, swingTimer, equipment.WeaponUpgradeLevel, stretch.X, stretch.Y, equipment.WeaponEnchantLines, overlayTime, reduceFlashes);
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

    /// <summary>Converts a 0..1 opacity to an alpha byte; exactly 255 when fully opaque so the default path is unchanged.</summary>
    private static byte OpacityToAlpha(float opacity) =>
        opacity >= 1f ? (byte)255 : opacity <= 0f ? (byte)0 : (byte)MathF.Round(opacity * 255f);
}
