// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Abstractions.World.Combat;
using Carbon.App.VectorArt.Animation;
using Carbon.App.VectorArt.Animation.Motion;
using Carbon.App.VectorArt.Animation.Poses;
using Carbon.App.VectorArt.Characters;
using Carbon.App.VectorArt.Characters.Armor;
using Carbon.App.VectorArt.Characters.Face;
using Carbon.App.VectorArt.Compiled;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.App.VectorArt.Items;
using Carbon.App.VectorArt.Painting;
using Carbon.App.VectorArt.Rendering.Rigs;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Enchanting;

namespace Carbon.App.VectorArt.Rendering;

/// <summary>
/// Walks a compiled <see cref="CompiledVectorRig"/>: poses its bones and calls the painters in layer order. Allocates
/// nothing (<c>stackalloc</c> bone and vertex buffers).
/// </summary>
public static class VectorRigRenderer
{
    // About one art pixel at 900p, for a preset with no low-resolution target.
    private const float ArtPixel = 1.5f;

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
        int heldBend = 0,
        HeadSeat? headSeat = null)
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
        bool isModularHuman = RigPoser.IsModularHuman(rig);
        bool hasEquippedArmor = equipment.HeadId != 0 || equipment.ChestId != 0 || equipment.LegsId != 0 || equipment.FeetId != 0;
        // A villager's rig brings its own look: it wears the face and hair of a player, but poses no arms and holds nothing.
        RigLook? person = rig.Look;
        CharacterPalette look = person?.Palette ?? palette ?? CharacterPalette.Default;

        Span<BonePose> bones = stackalloc BonePose[(int)VectorBoneId.Count];
        PoseMoment moment = new(clipName, timeOrNormalizedProgress, isNormalized, view, mirrorX)
        {
            Layers = layers,
            Jump = jumpPose,
            Tilt = tilt,
            PixelDesignUnits = (batch.MinLineThickness > 0f ? batch.MinLineThickness : ArtPixel) / uniformScale,
        };
        PoseComposer.Compose(rig, in moment, bones);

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
        bool underHead = isModularHuman && HeldRest.LiesUnderHead(rest, view, restWeight);
        bool behindBody = isNorth && !underHead;
        bool onBack = underHead && rest == HeldRestStyle.Sword;
        ColorRgba fist = isModularHuman && !onBack ? HitFlash.Apply(look.Skin, hitFlash) : default;
        HeldInHand held = equippedItem is null ? default : new HeldInHand
        {
            Rig = rig,
            Item = equippedItem,
            FootPosition = footPosition,
            Direction = direction,
            UniformScale = uniformScale,
            MirrorX = mirrorX,
            Action = action,
            SwingTimer = swingTimer,
            RestWeight = restWeight,
            Equipment = equipment,
            Stretch = stretch,
            Time = overlayTime,
            Fist = fist,
            ReduceFlashes = reduceFlashes,
            TipAngle = heldTipAngle,
            Bend = heldBend,
        };
        Vector2? tip = null;
        if (behindBody && equippedItem is not null)
        {
            tip = HeldItemRenderer.Draw(batch, in held, in bones[(int)VectorBoneId.ArmFront]);
        }

        bool hasCape = (isModularHuman || hasEquippedArmor) && equipment.ChestId != 0;
        if (hasCape && !isNorth)
        {
            CapeRenderer.Draw(batch, rig, in bones[(int)VectorBoneId.Cape], layers.CapeRadians, footPosition, sx * rig.TorsoWidthScale, sy, view, equipment.ChestId, art, hitFlash);
        }

        ArmourStyle headStyle = ArmorFinish.StyleOf(equipment.HeadId, art);
        bool showsHead = (isModularHuman || person is not null) && !HeadArmorPainter.HidesFaceAndHair(headStyle);
        RigOverlayPainter.DrawBehind(batch, rig, bones, footPosition, sx, sy, view, overlayTime, alpha, overlays);
        if (showsHead)
        {
            HairRenderer.DrawBehind(batch, rig, in bones[(int)VectorBoneId.Head], footPosition, sx, sy, view, in look, hitFlash);
        }

        CompiledVectorShape[] shapes = RigShapeChoice.Of(rig, overlays, full: batch.MinLineThickness > 0f);

        // The leading root shapes are the ground shadow: flames stand on it and behind everything else.
        int ground = 0;
        while (ground < shapes.Length && shapes[ground].Bone == VectorBoneId.Root)
        {
            ground++;
        }

        ShapeColouring colouring = new(hitFlash, alpha) { Palette = look, SupportsModularHuman = isModularHuman, Rank = overlays };
        RigFigure figure = new(rig, bones, footPosition, new Vector2(sx, sy), view, in colouring);
        RigPass.Draw(batch, in figure, shapes.AsSpan(0, ground), under);
        RigOverlayPainter.DrawFlames(batch, rig, footPosition, sx, isSide, overlayTime, alpha, overlays);
        // A villager's headgear is kept back, to lie over the face and hair drawn below.
        bool? headgear = person is null ? null : false;
        RigPass.Draw(batch, in figure, shapes.AsSpan(ground), under, headgear);
        if (isNorth)
        {
            RigPass.Draw(batch, in figure, shapes, under, headgear, cape: true);
        }

        if (person is { } villager)
        {
            DrawFaceAndHair(batch, in figure, villager.HairLine, hitFlash, FaceExpression.Of(clipName, layers.HitRemaining, overlayTime, ActorSeed(in look)));
            RigPass.Draw(batch, in figure, shapes, under, headgear: true);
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
                // What lies on the shoulder or the back passes behind the head, so the head goes back over it.
                tip = HeldItemRenderer.Draw(batch, in held, in bones[(int)VectorBoneId.ArmFront]);
                RigPass.DrawHead(batch, in figure, shapes.AsSpan(ground));
            }

            if (showsHead && person is null)
            {
                float hairLine = equipment.HeadId == 0 ? float.NegativeInfinity : HeadArmorModels.HairLine(headStyle);
                DrawFaceAndHair(batch, in figure, hairLine, hitFlash, FaceExpression.Of(clipName, layers.HitRemaining, overlayTime, ActorSeed(in look)));
            }

            HeadArmorPainter.Draw(batch, rig, in bones[(int)VectorBoneId.Headgear], footPosition, sx, sy, view, equipment.HeadId, art, hitFlash, equipment.ArmorFx.HeadLevel, equipment.ArmorFx.HeadGlow, overlayTime);
            // A raised arm passes in front of the hair and the hat.
            if (raisedFront || raisedBack)
            {
                ArmLayer over = ArmLayer.Over(raisedFront, raisedBack);
                RigPass.Draw(batch, in figure, shapes, over);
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
            tip = HeldItemRenderer.Draw(batch, in held, in bones[(int)VectorBoneId.ArmFront]);
        }

        RigOverlayPainter.DrawInFront(batch, rig, bones, footPosition, sx, sy, view, overlayTime, alpha, overlays);
        heldTip?.Position = tip;
        headSeat?.Position = new ShapePlacement(rig.GetBonePivot(VectorBoneId.Head), in bones[(int)VectorBoneId.Head], footPosition, sx, sy)
            .Place(new Vector2(0f, -headSeat.Share * rig.DesignHeight));
    }

    /// <summary>
    /// Paints the eyes of a rig whose eyes shine in the dark, where <see cref="DrawEntityRig"/> with the same arguments
    /// would put them. The caller draws this after the lighting, so that the dark does not cover them.
    /// </summary>
    public static void DrawEyes(
        GeometryBatch batch,
        CompiledVectorRig rig,
        Vector2 footPosition,
        Direction8 direction,
        string clipName,
        float timeOrNormalizedProgress,
        bool isNormalized,
        float overlayTime = 0f,
        float opacity = 1f)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(rig);

        float scale = rig.WorldHeight / rig.DesignHeight;
        bool mirrorX = IsMirrored(direction);
        RigView view = RigPoser.ViewOf(direction);
        Span<BonePose> bones = stackalloc BonePose[(int)VectorBoneId.Count];
        PoseMoment moment = new(clipName, timeOrNormalizedProgress, isNormalized, view, mirrorX)
        {
            PixelDesignUnits = (batch.MinLineThickness > 0f ? batch.MinLineThickness : ArtPixel) / scale,
        };
        PoseComposer.Compose(rig, in moment, bones);
        // Only a figure going about blinks elsewhere: the eyes of a blow stay on its head.
        bool wanders = !isNormalized && clipName is "idle" or "walk";
        RigOverlayPainter.DrawEyes(batch, rig, bones, footPosition, mirrorX ? -scale : scale, scale, view, overlayTime, OpacityToAlpha(opacity), wanders);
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

        (Vector2 footPos, float targetHeight) = PortraitFit.Of(rig, boxCenter, boxSize, direction);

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
        byte alpha = 255)
    {
        ArgumentNullException.ThrowIfNull(item);

        // Item shapes span roughly [-10..10], so 20 design units across.
        ItemShapePainter.Draw(batch, item, center, targetSize / 20f, rotationRad, ItemArtTint.None, alpha: alpha);
    }

    // The face (none on a head turned north) and, over it, the hair cut at the hair line.
    private static void DrawFaceAndHair(GeometryBatch batch, in RigFigure figure, float hairLine, float hitFlash, FaceExpression face)
    {
        CharacterPalette look = figure.Colouring.Palette;
        BonePose head = figure.Bones[(int)VectorBoneId.Head];
        if (figure.View != RigView.Back)
        {
            FaceRenderer.Draw(batch, figure.Rig, in head, figure.Origin, figure.Scale.X, figure.Scale.Y, figure.View == RigView.Front, figure.View == RigView.Side, in look, hitFlash, face);
        }

        HairRenderer.DrawOver(batch, figure.Rig, in head, figure.Origin, figure.Scale.X, figure.Scale.Y, figure.View, hairLine, in look, hitFlash);
    }

    // The same look blinks the same way; the caller's clock already tells remote players apart.
    private static int ActorSeed(in CharacterPalette look) =>
        (look.Skin.R * 7919) + (look.Hair.R * 104729) + (look.Iris.G * 31) + (look.HairPart * 613) + look.EyeStyle;

    /// <summary>Converts a 0..1 opacity to an alpha byte; exactly 255 when fully opaque so the default path is unchanged.</summary>
    private static byte OpacityToAlpha(float opacity) =>
        opacity >= 1f ? (byte)255 : opacity <= 0f ? (byte)0 : (byte)MathF.Round(opacity * 255f);
}
