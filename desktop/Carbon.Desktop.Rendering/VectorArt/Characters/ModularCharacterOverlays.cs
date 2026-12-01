// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Hud.Crafting;
using Carbon.Desktop.Rendering.VectorArt.Animation;
using Carbon.Desktop.Rendering.VectorArt.Items;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Catalog;
using Carbon.Items.Enchanting;

namespace Carbon.Desktop.Rendering.VectorArt.Characters;

/// <summary>
/// Renders modular character facial expressions, hairstyles, skin-tone overrides, and
/// equipped Head/Chest/Legs/Feet armor pieces directly onto an articulated rig's transformed skeleton bones.
/// </summary>
internal static class ModularCharacterOverlays
{
    /// <summary>Most shapes one eye draws (the full-detail eye).</summary>
    internal const int MaxEyeShapes = 6;

    /// <summary>Eye radius, in on-screen pixels, under which the simplified three-shape eye is drawn (#266).</summary>
    internal const float SmallEyeMaxPixels = 4.5f;

    private static readonly ColorRgba s_outline = new(20, 24, 36, 255);

    /// <summary>Substitutes tagged semantic skin/hair/eye shape roles on modular rigs.</summary>
    /// <remarks>The colours come from the look's <c>races.json</c> options (ADR-042), resolved into <paramref name="palette"/>.</remarks>
    public static ColorRgba ResolveModularColor(in CompiledVectorShape shape, in CharacterPalette palette, bool supportsModularHuman)
    {
        if (!supportsModularHuman || shape.Role == VectorPaletteRole.None)
        {
            return shape.Color;
        }

        return shape.Role switch
        {
            VectorPaletteRole.Skin => palette.Skin,
            VectorPaletteRole.SkinShadow => palette.SkinShadow,
            VectorPaletteRole.Hair => palette.Hair,
            VectorPaletteRole.None or VectorPaletteRole.Eye or _ => shape.Color,
        };
    }

    public static void DrawEquippedBackCape(
        GeometryBatch batch,
        CompiledVectorRig rig,
        in BonePose capePose,
        Vector2 origin,
        float sx,
        float sy,
        bool isNorth,
        ushort chestId,
        IVectorArtStore? art,
        float hitFlash,
        byte forgeLevel = 0,
        byte glow = 0,
        float fxTime = 0f)
    {
        if (chestId == 0)
        {
            return;
        }

        (ColorRgba mainCol, ColorRgba lightCol, ColorRgba darkCol) = ResolveCapePalette(chestId, art);

        Vector2 pivot = rig.GetBonePivot(VectorBoneId.Cape);
        Span<Vector2> outer = stackalloc Vector2[4];
        Span<Vector2> inner = stackalloc Vector2[4];
        float w = isNorth ? 8.4f : 7.4f;
        float tw = isNorth ? 6.2f : 5.4f;

        FillQuad(outer, pivot, capePose, origin, sx, sy, (-tw, -21.2f), (tw, -21.2f), (w, -4.4f), (-w, -4.4f));
        DrawOutlinedPoly(batch, outer, isNorth ? mainCol : darkCol, ApplyFlash(s_outline, hitFlash * 0.45f), 1.1f * MathF.Abs(sx), hitFlash);

        FillQuad(inner, pivot, capePose, origin, sx, sy, (-3.6f, -20.6f), (3.6f, -20.6f), (4.8f, -5.6f), (-4.8f, -5.6f));
        batch.FillConvexPolygon(inner, ApplyFlash(isNorth ? lightCol : mainCol, hitFlash));
    }

    public static void DrawLegAndFootArmor(
        GeometryBatch batch,
        CompiledVectorRig rig,
        in Span<BonePose> bones,
        Vector2 origin,
        float sx,
        float sy,
        bool isNorth,
        bool isSide,
        VisualEquipmentLoadout eq,
        IVectorArtStore? art,
        float hitFlash,
        float fxTime = 0f)
    {
        if (eq.LegsId != 0)
        {
            (ColorRgba legMain, ColorRgba kneePlate) = ResolveArmorColors(
                eq.LegsId,
                art,
                defaultPrimary: new ColorRgba(146, 64, 14, 255),
                defaultTrim: new ColorRgba(217, 119, 6, 255),
                eq.ArmorFx.LegsLevel);
            ColorRgba legOutline = PieceOutline(eq.ArmorFx.LegsLevel, eq.ArmorFx.LegsGlow, fxTime, hitFlash);

            if (isSide)
            {
                DrawLegPlate(batch, rig.GetBonePivot(VectorBoneId.LegLeft), bones[(int)VectorBoneId.LegLeft], origin, sx, sy, -1.6f, legMain, kneePlate, legOutline, hitFlash);
                DrawLegPlate(batch, rig.GetBonePivot(VectorBoneId.LegRight), bones[(int)VectorBoneId.LegRight], origin, sx, sy, 2.0f, legMain, kneePlate, legOutline, hitFlash);
            }
            else
            {
                DrawLegPlate(batch, rig.GetBonePivot(VectorBoneId.LegLeft), bones[(int)VectorBoneId.LegLeft], origin, sx, sy, -3.2f, legMain, kneePlate, legOutline, hitFlash);
                DrawLegPlate(batch, rig.GetBonePivot(VectorBoneId.LegRight), bones[(int)VectorBoneId.LegRight], origin, sx, sy, 3.2f, legMain, kneePlate, legOutline, hitFlash);
            }
        }

        if (eq.FeetId != 0)
        {
            (ColorRgba bootCol, ColorRgba trimCol) = ResolveArmorColors(
                eq.FeetId,
                art,
                defaultPrimary: new ColorRgba(180, 83, 9, 255),
                defaultTrim: new ColorRgba(250, 204, 21, 255),
                eq.ArmorFx.FeetLevel);
            ColorRgba bootOutline = PieceOutline(eq.ArmorFx.FeetLevel, eq.ArmorFx.FeetGlow, fxTime, hitFlash);

            float lx = isSide ? -1.8f : -3.4f;
            float rx = isSide ? 2.6f : 3.4f;
            DrawBootPlate(batch, rig.GetBonePivot(VectorBoneId.LegLeft), bones[(int)VectorBoneId.LegLeft], origin, sx, sy, lx, bootCol, trimCol, bootOutline, isNorth, hitFlash);
            DrawBootPlate(batch, rig.GetBonePivot(VectorBoneId.LegRight), bones[(int)VectorBoneId.LegRight], origin, sx, sy, rx, bootCol, trimCol, bootOutline, isNorth, hitFlash);
        }
    }

    public static void DrawChestAndArmArmor(
        GeometryBatch batch,
        CompiledVectorRig rig,
        in Span<BonePose> bones,
        Vector2 origin,
        float sx,
        float sy,
        bool isNorth,
        bool isSide,
        ushort chestId,
        IVectorArtStore? art,
        float hitFlash,
        byte forgeLevel = 0,
        byte glow = 0,
        float fxTime = 0f)
    {
        if (chestId == 0)
        {
            return;
        }

        ColorRgba bodyCol = new(146, 64, 14, 255);
        ColorRgba highCol = new(217, 119, 6, 255);
        ColorRgba trimCol = new(245, 158, 11, 255);
        ColorRgba gemCol = new(253, 224, 71, 255);

        if (art is not null && art.TryGetItem(chestId, out CompiledItemVectorArt? chestArt) && chestArt.ArmorPrimaryColor.A > 0)
        {
            bodyCol = chestArt.ArmorPrimaryColor;
            highCol = chestArt.ArmorSecondaryColor.A > 0 ? chestArt.ArmorSecondaryColor : chestArt.ArmorPrimaryColor;
            trimCol = chestArt.ArmorTrimColor.A > 0 ? chestArt.ArmorTrimColor : chestArt.AccentColor;
            gemCol = chestArt.AccentColor;
        }

        ItemArtTint forge = PieceTint(forgeLevel);
        bodyCol = forge.ApplyFill(bodyCol);
        highCol = forge.ApplyFill(highCol);
        trimCol = forge.ApplyFill(trimCol);

        Vector2 bodyPivot = rig.GetBonePivot(VectorBoneId.Body);
        ref readonly BonePose bodyPose = ref bones[(int)VectorBoneId.Body];
        bool isRobe = chestId == StarterGameCatalog.CrystalRobe;

        // Body-bone pieces follow the body's torso width (ADR-042 D11); arm pieces follow the arm bones.
        float tsx = sx * rig.TorsoWidthScale;
        Span<Vector2> plate = stackalloc Vector2[4];
        float bottomY = isRobe ? -7.2f : -10.8f;
        float bottomW = isRobe ? 6.6f : 5.5f;
        FillQuad(plate, bodyPivot, bodyPose, origin, tsx, sy, (-6.7f, -21.3f), (6.7f, -21.3f), (bottomW, bottomY), (-bottomW, bottomY));
        ColorRgba outlineCol = PieceOutline(forgeLevel, glow, fxTime, hitFlash);
        DrawOutlinedPoly(batch, plate, bodyCol, outlineCol, 1.1f * MathF.Abs(tsx), hitFlash);

        if (!isNorth)
        {
            float absScale = MathF.Abs(tsx);
            if (isRobe)
            {
                // Arcane robe V-lapel & glowing diamond clasp
                FillQuad(plate, bodyPivot, bodyPose, origin, tsx, sy, (-3.6f, -20.8f), (3.6f, -20.8f), (1.8f, -13.0f), (-1.8f, -13.0f));
                batch.FillConvexPolygon(plate, ApplyFlash(highCol, hitFlash));
                FillQuad(plate, bodyPivot, bodyPose, origin, tsx, sy, (-1.6f, -20.8f), (1.6f, -20.8f), (1.2f, -8.0f), (-1.2f, -8.0f));
                batch.FillConvexPolygon(plate, ApplyFlash(trimCol, hitFlash));
                FillQuad(plate, bodyPivot, bodyPose, origin, tsx, sy, (0f, -19.2f), (1.9f, -17.3f), (0f, -15.4f), (-1.9f, -17.3f));
                DrawOutlinedPoly(batch, plate, gemCol, outlineCol, 0.9f * absScale, hitFlash);
            }
            else if (chestId == StarterGameCatalog.IronChestplate)
            {
                // Sculpted steel cuirass highlight + center ridge + riveted belt
                FillQuad(plate, bodyPivot, bodyPose, origin, tsx, sy, (-4.8f, -20.4f), (4.8f, -20.4f), (3.2f, -13.4f), (-3.2f, -13.4f));
                batch.FillConvexPolygon(plate, ApplyFlash(highCol, hitFlash));
                Vector2 ridgeTop = Transform(new Vector2(0f, -20.4f), bodyPivot, bodyPose, origin, tsx, sy);
                Vector2 ridgeBot = Transform(new Vector2(0f, -13.2f), bodyPivot, bodyPose, origin, tsx, sy);
                batch.DrawLine(ridgeTop, ridgeBot, ApplyFlash(outlineCol, hitFlash * 0.5f), 1.0f * absScale);
                FillQuad(plate, bodyPivot, bodyPose, origin, tsx, sy, (-5.7f, -12.0f), (5.7f, -12.0f), (5.7f, -9.8f), (-5.7f, -9.8f));
                batch.FillConvexPolygon(plate, ApplyFlash(new ColorRgba(51, 65, 85, 255), hitFlash));
                FillQuad(plate, bodyPivot, bodyPose, origin, tsx, sy, (-1.5f, -12.3f), (1.5f, -12.3f), (1.5f, -9.5f), (-1.5f, -9.5f));
                DrawOutlinedPoly(batch, plate, trimCol, outlineCol, 0.9f * absScale, hitFlash);
            }
            else
            {
                // Tunic / leather brigandine chest panel + diagonal baldric strap + brass buckle
                FillQuad(plate, bodyPivot, bodyPose, origin, tsx, sy, (-4.4f, -20.2f), (4.4f, -20.2f), (3.4f, -13.2f), (-3.4f, -13.2f));
                batch.FillConvexPolygon(plate, ApplyFlash(highCol, hitFlash));
                FillQuad(plate, bodyPivot, bodyPose, origin, tsx, sy, (-5.6f, -21.0f), (-3.0f, -21.0f), (5.2f, -11.4f), (2.6f, -11.4f));
                DrawOutlinedPoly(batch, plate, new ColorRgba(92, 46, 14, 255), outlineCol, 0.85f * absScale, hitFlash);
                FillQuad(plate, bodyPivot, bodyPose, origin, tsx, sy, (-5.7f, -12.0f), (5.7f, -12.0f), (5.7f, -9.8f), (-5.7f, -9.8f));
                batch.FillConvexPolygon(plate, ApplyFlash(new ColorRgba(69, 26, 3, 255), hitFlash));
                FillQuad(plate, bodyPivot, bodyPose, origin, tsx, sy, (-1.3f, -12.2f), (1.3f, -12.2f), (1.3f, -9.6f), (-1.3f, -9.6f));
                DrawOutlinedPoly(batch, plate, trimCol, outlineCol, 0.85f * absScale, hitFlash);
            }
        }

        float absS = MathF.Abs(sx);
        Vector2 armFPivot = rig.GetBonePivot(VectorBoneId.ArmFront);
        ref readonly BonePose armFPose = ref bones[(int)VectorBoneId.ArmFront];
        Vector2 pauldronPos = Transform(isSide ? new Vector2(2.2f, -19.5f) : armFPivot + new Vector2(0.2f, 0f), armFPivot, armFPose, origin, sx, sy);
        batch.FillCircle(pauldronPos, 3.2f * absS, outlineCol, 12);
        batch.FillCircle(pauldronPos, 2.4f * absS, ApplyFlash(trimCol, hitFlash), 12);

        if (!isSide)
        {
            Vector2 armBPivot = rig.GetBonePivot(VectorBoneId.ArmBack);
            ref readonly BonePose armBPose = ref bones[(int)VectorBoneId.ArmBack];
            Vector2 backPauldron = Transform(armBPivot + new Vector2(-0.2f, 0f), armBPivot, armBPose, origin, sx, sy);
            batch.FillCircle(backPauldron, 3.0f * absS, outlineCol, 12);
            batch.FillCircle(backPauldron, 2.2f * absS, ApplyFlash(highCol, hitFlash), 12);
        }
    }

    public static void DrawFaceAndHair(
        GeometryBatch batch,
        CompiledVectorRig rig,
        in BonePose headPose,
        Vector2 origin,
        float sx,
        float sy,
        bool isSouth,
        bool isSide,
        bool isNorth,
        in CharacterPalette palette,
        ushort equippedHeadId,
        float hitFlash)
    {
        Vector2 headPivot = rig.GetBonePivot(VectorBoneId.Head);
        float absS = MathF.Abs(sx);
        int hairStyle = palette.HairPart;
        int faceStyle = palette.EyeStyle;
        ColorRgba hairMain = palette.Hair;
        ColorRgba hairHi = palette.HairHighlight;
        ColorRgba outlineCol = ApplyFlash(s_outline, hitFlash * 0.45f);

        bool closedVisor = equippedHeadId == StarterGameCatalog.IronHelmet;
        if (!isNorth && !closedVisor)
        {
            ColorRgba irisColor = palette.Iris;
            float eyeH = faceStyle == 2 ? 1.15f : 1.55f;
            float browTilt = faceStyle == 1 ? 0.8f : -0.2f;
            float pixel = OnePixel(batch);

            // #266: brows in a darkened hair colour, so light hair never merges with the eye whites.
            ColorRgba browCol = ApplyFlash(Mix(hairMain, s_outline, 0.55f), hitFlash);
            if (isSouth)
            {
                Vector2 leftEye = Transform(new Vector2(-2.5f, -26.0f), headPivot, headPose, origin, sx, sy);
                Vector2 rightEye = Transform(new Vector2(2.5f, -26.0f), headPivot, headPose, origin, sx, sy);
                float rx = 1.3f * absS;
                float ry = eyeH * absS;
                DrawEye(batch, leftEye, rx, ry, 1f, irisColor, hitFlash, pixel);
                DrawEye(batch, rightEye, rx, ry, -1f, irisColor, hitFlash, pixel);

                if (IsSmallEye(rx, ry, pixel))
                {
                    DrawSmallBrow(batch, leftEye, rx, ry, browCol, pixel);
                    DrawSmallBrow(batch, rightEye, rx, ry, browCol, pixel);
                }
                else
                {
                    Vector2 bl0 = Transform(new Vector2(-3.8f, -28.0f - browTilt), headPivot, headPose, origin, sx, sy);
                    Vector2 bl1 = Transform(new Vector2(-1.2f, -27.8f + browTilt), headPivot, headPose, origin, sx, sy);
                    Vector2 br0 = Transform(new Vector2(1.2f, -27.8f + browTilt), headPivot, headPose, origin, sx, sy);
                    Vector2 br1 = Transform(new Vector2(3.8f, -28.0f - browTilt), headPivot, headPose, origin, sx, sy);
                    batch.DrawLine(bl0, bl1, browCol, MathF.Max(1f, 0.95f * absS));
                    batch.DrawLine(br0, br1, browCol, MathF.Max(1f, 0.95f * absS));
                }
            }
            else if (isSide)
            {
                Vector2 eye = Transform(new Vector2(3.5f, -26.0f), headPivot, headPose, origin, sx, sy);
                float rx = 1.15f * absS;
                float ry = eyeH * absS;
                DrawEye(batch, eye, rx, ry, MathF.Sign(sx), irisColor, hitFlash, pixel);
                if (IsSmallEye(rx, ry, pixel))
                {
                    DrawSmallBrow(batch, eye, rx, ry, browCol, pixel);
                }
            }
        }

        if (closedVisor)
        {
            return;
        }

        Span<Vector2> poly = stackalloc Vector2[4];
        if (isNorth)
        {
            Vector2 domeCenter = Transform(new Vector2(0f, -26.8f), headPivot, headPose, origin, sx, sy);
            batch.FillCircle(domeCenter, 6.9f * absS, outlineCol, 14);
            batch.FillCircle(domeCenter, 6.0f * absS, ApplyFlash(hairMain, hitFlash), 14);

            if (hairStyle == 1)
            {
                Span<Vector2> tri = stackalloc Vector2[3];
                FillTri(tri, headPivot, headPose, origin, sx, sy, (-6.2f, -29.2f), (-2.8f, -35.6f), (0.2f, -29.8f));
                DrawOutlinedPoly(batch, tri, hairMain, outlineCol, 0.85f * absS, hitFlash);
                FillTri(tri, headPivot, headPose, origin, sx, sy, (-2.0f, -29.8f), (0.6f, -36.4f), (3.4f, -29.4f));
                DrawOutlinedPoly(batch, tri, hairHi, outlineCol, 0.85f * absS, hitFlash);
                FillTri(tri, headPivot, headPose, origin, sx, sy, (2.0f, -29.4f), (5.6f, -34.6f), (6.2f, -28.8f));
                DrawOutlinedPoly(batch, tri, hairMain, outlineCol, 0.85f * absS, hitFlash);
            }
            else if (hairStyle == 2)
            {
                FillQuad(poly, headPivot, headPose, origin, sx, sy, (-6.4f, -26.5f), (6.4f, -26.5f), (5.2f, -18.2f), (-5.2f, -18.2f));
                DrawOutlinedPoly(batch, poly, hairHi, outlineCol, 0.9f * absS, hitFlash);
            }
            else
            {
                FillQuad(poly, headPivot, headPose, origin, sx, sy, (-5.4f, -25.8f), (5.4f, -25.8f), (4.2f, -21.2f), (-4.2f, -21.2f));
                DrawOutlinedPoly(batch, poly, hairMain, outlineCol, 0.85f * absS, hitFlash);
            }
        }

        if (isSouth || isSide)
        {
            if (hairStyle == 1)
            {
                Span<Vector2> tri = stackalloc Vector2[3];
                FillTri(tri, headPivot, headPose, origin, sx, sy, (-6.8f, -29.0f), (-3.2f, -35.8f), (0.0f, -29.4f));
                DrawOutlinedPoly(batch, tri, hairMain, outlineCol, 0.9f * absS, hitFlash);
                FillTri(tri, headPivot, headPose, origin, sx, sy, (-2.2f, -29.4f), (0.5f, -36.5f), (3.4f, -29.2f));
                DrawOutlinedPoly(batch, tri, hairHi, outlineCol, 0.9f * absS, hitFlash);
                FillTri(tri, headPivot, headPose, origin, sx, sy, (1.8f, -29.2f), (5.8f, -34.8f), (6.8f, -28.8f));
                DrawOutlinedPoly(batch, tri, hairMain, outlineCol, 0.9f * absS, hitFlash);
            }
            else if (hairStyle == 2)
            {
                FillQuad(poly, headPivot, headPose, origin, sx, sy, (-6.8f, -29.0f), (6.8f, -29.0f), (5.4f, -33.2f), (-5.4f, -33.2f));
                DrawOutlinedPoly(batch, poly, hairMain, outlineCol, 0.9f * absS, hitFlash);
                if (isSouth)
                {
                    FillQuad(poly, headPivot, headPose, origin, sx, sy, (-7.2f, -28.8f), (-5.2f, -28.8f), (-5.6f, -19.5f), (-7.4f, -20.5f));
                    DrawOutlinedPoly(batch, poly, hairHi, outlineCol, 0.8f * absS, hitFlash);
                    FillQuad(poly, headPivot, headPose, origin, sx, sy, (5.2f, -28.8f), (7.2f, -28.8f), (7.4f, -20.5f), (5.6f, -19.5f));
                    DrawOutlinedPoly(batch, poly, hairHi, outlineCol, 0.8f * absS, hitFlash);
                }
            }
            else if (hairStyle == 3)
            {
                FillQuad(poly, headPivot, headPose, origin, sx, sy, (-6.6f, -28.6f), (6.6f, -29.6f), (4.6f, -33.6f), (-5.2f, -32.6f));
                DrawOutlinedPoly(batch, poly, hairHi, outlineCol, 0.9f * absS, hitFlash);
            }
            else
            {
                FillQuad(poly, headPivot, headPose, origin, sx, sy, (-6.6f, -28.8f), (6.6f, -28.8f), (5.2f, -33.0f), (-5.2f, -33.0f));
                DrawOutlinedPoly(batch, poly, hairMain, outlineCol, 0.9f * absS, hitFlash);
            }
        }
    }

    public static void DrawHeadArmor(
        GeometryBatch batch,
        CompiledVectorRig rig,
        in BonePose headgearPose,
        Vector2 origin,
        float sx,
        float sy,
        bool isSouth,
        bool isNorth,
        ushort headId,
        IVectorArtStore? art,
        float hitFlash,
        byte forgeLevel = 0,
        byte glow = 0,
        float fxTime = 0f)
    {
        if (headId == 0)
        {
            return;
        }

        Vector2 pivot = rig.GetBonePivot(VectorBoneId.Headgear);
        float absS = MathF.Abs(sx);
        Span<Vector2> poly = stackalloc Vector2[4];
        ColorRgba outlineCol = PieceOutline(forgeLevel, glow, fxTime, hitFlash);

        if (headId == StarterGameCatalog.LeatherCap)
        {
            (ColorRgba capMain, ColorRgba plumeTrim) = ResolveArmorColors(
                headId,
                art,
                defaultPrimary: new ColorRgba(180, 83, 9, 255),
                defaultTrim: new ColorRgba(250, 204, 21, 255),
                forgeLevel);
            FillQuad(poly, pivot, headgearPose, origin, sx, sy, (-7.6f, -28.6f), (7.6f, -28.6f), (2.2f, -37.2f), (-4.0f, -35.8f));
            DrawOutlinedPoly(batch, poly, capMain, outlineCol, 1.1f * absS, hitFlash);
            FillQuad(poly, pivot, headgearPose, origin, sx, sy, (2.6f, -32.6f), (7.8f, -37.8f), (8.4f, -35.2f), (4.0f, -31.2f));
            DrawOutlinedPoly(batch, poly, plumeTrim, outlineCol, 0.8f * absS, hitFlash);
        }
        else if (headId == StarterGameCatalog.IronHelmet)
        {
            (ColorRgba helmMain, ColorRgba crestTrim) = ResolveArmorColors(
                headId,
                art,
                defaultPrimary: new ColorRgba(203, 213, 225, 255),
                defaultTrim: new ColorRgba(220, 38, 38, 255),
                forgeLevel);
            FillQuad(poly, pivot, headgearPose, origin, sx, sy, (-7.5f, -28.2f), (7.5f, -28.2f), (6.4f, -34.8f), (-6.4f, -34.8f));
            DrawOutlinedPoly(batch, poly, helmMain, outlineCol, 1.2f * absS, hitFlash);
            if (isNorth)
            {
                FillQuad(poly, pivot, headgearPose, origin, sx, sy, (-6.8f, -28.4f), (6.8f, -28.4f), (6.2f, -23.0f), (-6.2f, -23.0f));
                DrawOutlinedPoly(batch, poly, new ColorRgba(148, 163, 184, 255), outlineCol, 1.0f * absS, hitFlash);
            }
            else
            {
                FillQuad(poly, pivot, headgearPose, origin, sx, sy, (-4.8f, -28.2f), (4.8f, -28.2f), (4.8f, -26.4f), (-4.8f, -26.4f));
                batch.FillConvexPolygon(poly, outlineCol);
                FillQuad(poly, pivot, headgearPose, origin, sx, sy, (-3.4f, -27.7f), (3.4f, -27.7f), (3.4f, -26.9f), (-3.4f, -26.9f));
                batch.FillConvexPolygon(poly, ApplyFlash(new ColorRgba(125, 211, 252, 255), hitFlash));
            }

            FillQuad(poly, pivot, headgearPose, origin, sx, sy, (-2.0f, -34.4f), (2.2f, -34.4f), (0.6f, -39.6f), (-2.4f, -37.6f));
            DrawOutlinedPoly(batch, poly, crestTrim, outlineCol, 0.9f * absS, hitFlash);

            if (isSouth)
            {
                Span<Vector2> wing = stackalloc Vector2[3];
                FillTri(wing, pivot, headgearPose, origin, sx, sy, (-8.8f, -29.6f), (-6.4f, -32.2f), (-6.8f, -27.8f));
                DrawOutlinedPoly(batch, wing, new ColorRgba(250, 204, 21, 255), outlineCol, 0.8f * absS, hitFlash);
                FillTri(wing, pivot, headgearPose, origin, sx, sy, (8.8f, -29.6f), (6.8f, -27.8f), (6.4f, -32.2f));
                DrawOutlinedPoly(batch, wing, new ColorRgba(250, 204, 21, 255), outlineCol, 0.8f * absS, hitFlash);
            }
        }
        else if (headId == StarterGameCatalog.CrystalCrown)
        {
            (ColorRgba crownBand, ColorRgba crystalMain) = ResolveArmorColors(
                headId,
                art,
                defaultPrimary: new ColorRgba(250, 204, 21, 255),
                defaultTrim: new ColorRgba(34, 211, 238, 255),
                forgeLevel);
            FillQuad(poly, pivot, headgearPose, origin, sx, sy, (-6.8f, -29.6f), (6.8f, -29.6f), (6.6f, -31.8f), (-6.6f, -31.8f));
            DrawOutlinedPoly(batch, poly, crownBand, outlineCol, 0.9f * absS, hitFlash);

            Span<Vector2> spire = stackalloc Vector2[3];
            FillTri(spire, pivot, headgearPose, origin, sx, sy, (-2.4f, -31.6f), (0.0f, -38.8f), (2.4f, -31.6f));
            DrawOutlinedPoly(batch, spire, crystalMain, outlineCol, 0.9f * absS, hitFlash);
            Vector2 gem = Transform(new Vector2(0f, -34.2f), pivot, headgearPose, origin, sx, sy);
            batch.FillCircle(gem, 1.5f * absS, ApplyFlash(new ColorRgba(207, 250, 254, 255), hitFlash), 8);
        }
        else
        {
            (ColorRgba hoodMain, ColorRgba hoodTrim) = ResolveArmorColors(
                headId,
                art,
                defaultPrimary: new ColorRgba(71, 85, 105, 255),
                defaultTrim: new ColorRgba(203, 213, 225, 255),
                forgeLevel);
            FillQuad(poly, pivot, headgearPose, origin, sx, sy, (-7.2f, -28.6f), (7.2f, -28.6f), (5.2f, -35.6f), (-5.2f, -35.6f));
            DrawOutlinedPoly(batch, poly, hoodMain, outlineCol, 1.0f * absS, hitFlash);
            FillQuad(poly, pivot, headgearPose, origin, sx, sy, (-7.4f, -28.6f), (7.4f, -28.6f), (7.0f, -30.2f), (-7.0f, -30.2f));
            DrawOutlinedPoly(batch, poly, hoodTrim, outlineCol, 0.8f * absS, hitFlash);
        }
    }

    private static (ColorRgba Main, ColorRgba Trim) ResolveArmorColors(
        ushort itemId,
        IVectorArtStore? art,
        ColorRgba defaultPrimary,
        ColorRgba defaultTrim,
        byte forgeLevel = 0)
    {
        ItemArtTint forge = PieceTint(forgeLevel);
        if (art is not null && art.TryGetItem(itemId, out CompiledItemVectorArt? itemArt) && itemArt.ArmorPrimaryColor.A > 0)
        {
            return (
                forge.ApplyFill(itemArt.ArmorPrimaryColor),
                forge.ApplyFill(itemArt.ArmorTrimColor.A > 0 ? itemArt.ArmorTrimColor : itemArt.AccentColor));
        }

        return (forge.ApplyFill(defaultPrimary), forge.ApplyFill(defaultTrim));
    }

    // Prompt #19: forge recolours a worn piece like its icon (the band's metal tint).
    internal static ItemArtTint PieceTint(byte forgeLevel) =>
        forgeLevel == 0 ? ItemArtTint.None : EnhancementTierStyles.Get(forgeLevel).Tint;

    // Prompt #19: an enchanted piece is outlined in its pulsing aura colour; a forged one gets the band's bright edge.
    internal static ColorRgba PieceOutline(byte forgeLevel, byte glow, float fxTime, float hitFlash)
    {
        EnchantGlow aura = EnchantGlow.Unpack(glow);
        if (aura.Lines > 0)
        {
            ColorRgba c = EnchantAuraStyles.GetColour(aura.Kind, fxTime);
            float pulse = 0.5f + (0.5f * MathF.Sin(fxTime * 3f));
            ColorRgba core = EnchantAuraStyles.Core(c);
            return ApplyFlash(
                new ColorRgba((byte)(c.R + ((core.R - c.R) * pulse)), (byte)(c.G + ((core.G - c.G) * pulse)), (byte)(c.B + ((core.B - c.B) * pulse)), 255),
                hitFlash * 0.45f);
        }

        return ApplyFlash(forgeLevel == 0 ? s_outline : EnhancementTierStyles.Get(forgeLevel).Tint.ApplyOutline(s_outline), hitFlash * 0.45f);
    }

    private static (ColorRgba Main, ColorRgba Light, ColorRgba Dark) ResolveCapePalette(ushort chestId, IVectorArtStore? art)
    {
        if (art is not null && art.TryGetItem(chestId, out CompiledItemVectorArt? itemArt) && itemArt.ArmorPrimaryColor.A > 0)
        {
            ColorRgba main = chestId == StarterGameCatalog.IronChestplate
                ? new ColorRgba(220, 38, 38, 255)
                : itemArt.ArmorPrimaryColor;
            ColorRgba light = chestId == StarterGameCatalog.IronChestplate
                ? new ColorRgba(248, 113, 113, 255)
                : (itemArt.ArmorSecondaryColor.A > 0 ? itemArt.ArmorSecondaryColor : itemArt.AccentColor);
            ColorRgba dark = new((byte)(main.R / 2), (byte)(main.G / 2), (byte)(main.B / 2), 255);
            return (main, light, dark);
        }

        return (uint)chestId switch
        {
            StarterGameCatalog.IronChestplate => (new ColorRgba(220, 38, 38, 255), new ColorRgba(248, 113, 113, 255), new ColorRgba(127, 29, 29, 255)),
            StarterGameCatalog.CrystalRobe => (new ColorRgba(67, 56, 202, 255), new ColorRgba(56, 189, 248, 255), new ColorRgba(30, 27, 75, 255)),
            _ => (new ColorRgba(146, 64, 14, 255), new ColorRgba(217, 119, 6, 255), new ColorRgba(92, 40, 8, 255)),
        };
    }

    private static void DrawLegPlate(
        GeometryBatch batch,
        Vector2 pivot,
        in BonePose pose,
        Vector2 origin,
        float sx,
        float sy,
        float legX,
        ColorRgba main,
        ColorRgba knee,
        ColorRgba outline,
        float hitFlash)
    {
        float absS = MathF.Abs(sx);
        Span<Vector2> poly = stackalloc Vector2[4];
        FillQuad(poly, pivot, pose, origin, sx, sy, (legX - 2.0f, -9.8f), (legX + 2.0f, -9.8f), (legX + 2.1f, -3.8f), (legX - 2.1f, -3.8f));
        DrawOutlinedPoly(batch, poly, main, outline, 0.9f * absS, hitFlash);
        Vector2 kp = Transform(new Vector2(legX, -5.8f), pivot, pose, origin, sx, sy);
        batch.FillCircle(kp, 1.6f * absS, ApplyFlash(knee, hitFlash), 8);
    }

    private static void DrawBootPlate(
        GeometryBatch batch,
        Vector2 pivot,
        in BonePose pose,
        Vector2 origin,
        float sx,
        float sy,
        float legX,
        ColorRgba bootCol,
        ColorRgba trimCol,
        ColorRgba outline,
        bool isNorth,
        float hitFlash)
    {
        float absS = MathF.Abs(sx);
        Vector2 footPos = Transform(new Vector2(legX, -1.2f), pivot, pose, origin, sx, sy);
        batch.FillCircle(footPos, 2.5f * absS, outline, 10);
        batch.FillCircle(footPos, 1.9f * absS, ApplyFlash(bootCol, hitFlash), 10);
        if (!isNorth)
        {
            Vector2 cuffPos = Transform(new Vector2(legX, -3.5f), pivot, pose, origin, sx, sy);
            batch.FillCircle(cuffPos, 1.5f * absS, ApplyFlash(trimCol, hitFlash), 8);
        }
    }

    /// <summary>
    /// Builds one eye as a list of shapes (#266). Under <see cref="SmallEyeMaxPixels"/> on-screen pixels the eye is at
    /// most three pixel-snapped rectangles (white, dark pupil toward <paramref name="lookX"/>, one specular pixel), so
    /// idle and walk frames read the same instead of as speckle; larger eyes keep the full lash, iris and highlight detail.
    /// </summary>
    /// <param name="shapes">Destination; at least <see cref="MaxEyeShapes"/> long.</param>
    /// <param name="center">Eye centre in batch units.</param>
    /// <param name="rx">Horizontal radius in batch units.</param>
    /// <param name="ry">Vertical radius in batch units.</param>
    /// <param name="lookX">Side the pupil sits on: +1 right, -1 left (toward the face centre, or the facing side).</param>
    /// <param name="iris">Iris colour.</param>
    /// <param name="hitFlash">Hit flash amount.</param>
    /// <param name="pixel">Size of one on-screen (or low-res) pixel in batch units.</param>
    /// <returns>The number of shapes written.</returns>
    internal static int BuildEye(Span<EyeShape> shapes, Vector2 center, float rx, float ry, float lookX, ColorRgba iris, float hitFlash, float pixel)
    {
        ColorRgba lashCol = ApplyFlash(s_outline, hitFlash * 0.45f);
        if (IsSmallEye(rx, ry, pixel))
        {
            int w = Math.Max(2, (int)MathF.Round(2f * rx / pixel));
            int h = Math.Max(2, (int)MathF.Round(2f * ry / pixel));
            float left = Snap(center.X - (w * pixel * 0.5f), pixel);
            float top = Snap(center.Y - (h * pixel * 0.5f), pixel);
            // Wide eyes centre the pupil between white columns; narrow ones push it toward lookX.
            int pw = w >= 4 ? w - 2 : w - 1;
            float pupilLeft = w >= 4 ? left + pixel : (lookX >= 0f ? left + pixel : left);
            shapes[0] = EyeShape.Rect(new Vector2(left, top), new Vector2(w * pixel, h * pixel), ApplyFlash(new ColorRgba(248, 250, 252, 255), hitFlash));
            shapes[1] = EyeShape.Rect(new Vector2(pupilLeft, top), new Vector2(pw * pixel, h * pixel), ApplyFlash(Mix(iris, s_outline, 0.45f), hitFlash));
            if (pw < 2 || h < 3)
            {
                return 2;
            }

            // One catch-light pixel, top-left of the pupil on both eyes (one light direction).
            shapes[2] = EyeShape.Rect(new Vector2(pupilLeft, top), new Vector2(pixel, pixel), ColorRgba.White);
            return 3;
        }

        float r = MathF.Max(rx, ry);
        shapes[0] = EyeShape.Circle(center, r * 1.05f, lashCol);
        shapes[1] = EyeShape.Circle(center, r * 0.88f, ApplyFlash(new ColorRgba(248, 250, 252, 255), hitFlash));
        shapes[2] = EyeShape.Circle(center + new Vector2(0f, r * 0.06f), r * 0.62f, ApplyFlash(iris, hitFlash));
        shapes[3] = EyeShape.Circle(center + new Vector2(0f, r * 0.08f), r * 0.28f, lashCol);
        shapes[4] = EyeShape.Line(center + new Vector2(-r * 1.15f, -r * 0.78f), center + new Vector2(r * 1.15f, -r * 0.78f), MathF.Max(1.0f, r * 0.36f), lashCol);
        shapes[5] = EyeShape.Circle(center + new Vector2(-r * 0.26f, -r * 0.28f), MathF.Max(0.75f, r * 0.24f), ColorRgba.White);
        return MaxEyeShapes;
    }

    /// <summary>Gets whether an eye of these radii draws the simplified small eye at this pixel size.</summary>
    internal static bool IsSmallEye(float rx, float ry, float pixel) => MathF.Max(rx, ry) / pixel < SmallEyeMaxPixels;

    // One on-screen pixel in batch units: pixel-art mode sets the batch minimum line width to one low-res pixel.
    private static float OnePixel(GeometryBatch batch) => batch.MinLineThickness > 0f ? batch.MinLineThickness : 1f;

    private static void DrawEye(GeometryBatch batch, Vector2 center, float rx, float ry, float lookX, ColorRgba iris, float hitFlash, float pixel)
    {
        Span<EyeShape> shapes = stackalloc EyeShape[MaxEyeShapes];
        int count = BuildEye(shapes, center, rx, ry, lookX, iris, hitFlash, pixel);
        for (int i = 0; i < count; i++)
        {
            ref readonly EyeShape e = ref shapes[i];
            switch (e.Kind)
            {
                case EyeShapeKind.Rect:
                    batch.FillRectangle(new RectangleF(e.A.X, e.A.Y, e.B.X, e.B.Y), e.Color);
                    break;
                case EyeShapeKind.Circle:
                    batch.FillCircle(e.A, e.Size, e.Color, 10);
                    break;
                case EyeShapeKind.Line:
                default:
                    batch.DrawLine(e.A, e.B, e.Color, e.Size);
                    break;
            }
        }
    }

    // One flat row, one pixel above the eye white, a pixel wider on the outer side.
    private static void DrawSmallBrow(GeometryBatch batch, Vector2 eye, float rx, float ry, ColorRgba color, float pixel)
    {
        int w = Math.Max(2, (int)MathF.Round(2f * rx / pixel));
        int h = Math.Max(2, (int)MathF.Round(2f * ry / pixel));
        float left = Snap(eye.X - (w * pixel * 0.5f), pixel);
        float top = Snap(eye.Y - (h * pixel * 0.5f), pixel);
        batch.FillRectangle(new RectangleF(left, top - (2f * pixel), w * pixel, pixel), color);
    }

    private static float Snap(float v, float pixel) => MathF.Round(v / pixel) * pixel;

    private static ColorRgba Mix(ColorRgba a, ColorRgba b, float t) => new(
        (byte)(a.R + ((b.R - a.R) * t)),
        (byte)(a.G + ((b.G - a.G) * t)),
        (byte)(a.B + ((b.B - a.B) * t)),
        a.A);

    private static void DrawOutlinedPoly(GeometryBatch batch, Span<Vector2> pts, ColorRgba fill, ColorRgba outline, float stroke, float hitFlash)
    {
        for (int i = 0; i < pts.Length; i++)
        {
            batch.DrawLine(pts[i], pts[(i + 1) % pts.Length], outline, stroke);
        }

        batch.FillConvexPolygon(pts, ApplyFlash(fill, hitFlash));
    }

    private static void FillQuad(
        Span<Vector2> quad,
        Vector2 pivot,
        in BonePose bone,
        Vector2 origin,
        float sx,
        float sy,
        (float X, float Y) p0,
        (float X, float Y) p1,
        (float X, float Y) p2,
        (float X, float Y) p3)
    {
        quad[0] = Transform(new Vector2(p0.X, p0.Y), pivot, in bone, origin, sx, sy);
        quad[1] = Transform(new Vector2(p1.X, p1.Y), pivot, in bone, origin, sx, sy);
        quad[2] = Transform(new Vector2(p2.X, p2.Y), pivot, in bone, origin, sx, sy);
        quad[3] = Transform(new Vector2(p3.X, p3.Y), pivot, in bone, origin, sx, sy);
    }

    private static void FillTri(
        Span<Vector2> tri,
        Vector2 pivot,
        in BonePose bone,
        Vector2 origin,
        float sx,
        float sy,
        (float X, float Y) p0,
        (float X, float Y) p1,
        (float X, float Y) p2)
    {
        tri[0] = Transform(new Vector2(p0.X, p0.Y), pivot, in bone, origin, sx, sy);
        tri[1] = Transform(new Vector2(p1.X, p1.Y), pivot, in bone, origin, sx, sy);
        tri[2] = Transform(new Vector2(p2.X, p2.Y), pivot, in bone, origin, sx, sy);
    }

    private static Vector2 Transform(Vector2 local, Vector2 bonePivot, in BonePose bone, Vector2 origin, float sx, float sy)
    {
        float cosB = MathF.Cos(bone.RotRad);
        float sinB = MathF.Sin(bone.RotRad);
        float lx = (local.X - bonePivot.X) * bone.ScaleX;
        float ly = (local.Y - bonePivot.Y) * bone.ScaleY;
        float rx = bonePivot.X + (lx * cosB) - (ly * sinB) + bone.Dx;
        float ry = bonePivot.Y + (lx * sinB) + (ly * cosB) + bone.Dy;
        return origin + RigTilt.Rotate(new Vector2(rx * sx, ry * sy), bone.TiltRadians);
    }

    private static ColorRgba ApplyFlash(ColorRgba src, float flash)
    {
        if (flash <= 0.001f)
        {
            return src;
        }

        float f = Math.Clamp(flash, 0f, 1f);
        byte r = (byte)Math.Clamp(src.R + ((255f - src.R) * f), 0f, 255f);
        byte g = (byte)Math.Clamp(src.G + ((220f - src.G) * f), 0f, 255f);
        byte b = (byte)Math.Clamp(src.B + ((220f - src.B) * f), 0f, 255f);
        return new ColorRgba(r, g, b, src.A);
    }
}
