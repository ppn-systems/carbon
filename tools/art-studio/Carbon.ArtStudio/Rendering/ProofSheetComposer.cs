// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using Carbon.ArtStudio.Catalog;
using Carbon.ArtStudio.Validation;
using Carbon.Desktop.Rendering.Capture;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Biomes;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Items.Catalog;
using Silk.NET.OpenGL;

namespace Carbon.ArtStudio.Rendering;

/// <summary>
/// Renders engine-true 1280×720 4-panel Proof Sheets combining ADR-051 integer-upscaled pixel-art world panels and
/// native HUD widget panels, then saves PNG via <see cref="FrameReader"/> + <see cref="PngEncoder"/>.
/// </summary>
internal sealed class ProofSheetComposer : IDisposable
{
    public const int SheetWidth = 1280;
    public const int SheetHeight = 720;

    private const float ArtPixel = 1.5f;
    private static readonly ColorRgba s_bg = new(13, 18, 29, 255);
    private static readonly ColorRgba s_headerBg = new(17, 24, 39, 255);
    private static readonly ColorRgba s_panelBorder = new(45, 58, 82, 255);
    private static readonly ColorRgba s_hudSlot = new(24, 31, 46, 255);
    private static readonly ColorRgba s_paper = new(150, 160, 170, 255);
    private static readonly ColorRgba s_grass = new(58, 92, 60, 255);
    private static readonly ColorRgba s_stone = new(72, 80, 92, 255);
    private static readonly ColorRgba s_snow = new(175, 190, 206, 255);
    private static readonly ColorRgba s_water = new(56, 133, 163, 255);
    private static readonly ColorRgba s_duskGrass = new(32, 48, 44, 255);
    private static readonly ColorRgba s_white = new(241, 245, 249, 255);
    private static readonly ColorRgba s_muted = new(148, 163, 184, 255);
    private static readonly ColorRgba s_gold = new(250, 204, 21, 255);
    private static readonly ColorRgba s_green = new(74, 222, 128, 255);
    private static readonly ColorRgba s_red = new(248, 113, 113, 255);
    private static readonly ColorRgba s_black = new(0, 0, 0, 255);

    private readonly IGraphicsDevice _device;
    private readonly GeometryBatch _geometry;
    private readonly SpriteBatch _sprites;
    private readonly GameFontSet _fonts;
    private readonly ItemRules _itemRules;
    private readonly PixelPanelSurface _pixelPanel;
    private readonly Matrix4x4 _screen;

    public ProofSheetComposer(IGraphicsDevice device)
    {
        _device = device;
        _geometry = new GeometryBatch(device);
        _sprites = new SpriteBatch(device);
        _fonts = GameFontLoader.LoadFontSet(device, null, 1f);
        _itemRules = ItemRules.LoadShippedDefaults();
        _pixelPanel = new PixelPanelSurface(device);
        _screen = Matrix4x4.CreateOrthographicOffCenter(0f, SheetWidth, SheetHeight, 0f, -1f, 1f);
    }

    public (float? MaxIoU, string? ClosestCode, List<AuditFinding> Findings) RenderSheet(CompiledTarget target, string outputPngPath)
    {
        float? maxIoU = null;
        string? closest = null;
        if (target.Item is { } item && target.Category is ArtCategory.WeaponOrTool or ArtCategory.Armor or ArtCategory.ConsumableOrMaterial)
        {
            (float iou, string code) = SilhouetteIoUScorer.ScoreAgainstShipped(_device, _geometry, item, target.SilhouetteLibrary, _itemRules);
            maxIoU = iou;
            closest = code;
        }

        List<AuditFinding> findings = QualityAuditor.Audit(target, maxIoU, closest);
        bool hasErrors = false;
        foreach (AuditFinding f in findings)
        {
            if (f.Severity == AuditSeverity.Error)
            {
                hasErrors = true;
                break;
            }
        }

        _device.StateCache.BindFramebuffer(0);
        _device.SetViewport(0, 0, SheetWidth, SheetHeight);
        _device.SetClearColor(new Vector4(s_bg.R / 255f, s_bg.G / 255f, s_bg.B / 255f, 1f));
        _device.Clear(ClearBufferMask.ColorBufferBit);

        RectangleF p1 = new(16f, 56f, 616f, 318f);
        RectangleF p2 = new(648f, 56f, 616f, 318f);
        RectangleF p3 = new(16f, 388f, 616f, 318f);
        RectangleF p4 = new(648f, 388f, 616f, 318f);

        (string l1, string l2, string l3, string l4) labels = target.Category switch
        {
            ArtCategory.WeaponOrTool or ArtCategory.Armor or ArtCategory.ConsumableOrMaterial or ArtCategory.UiIcon =>
                this.RenderItemPanels(target, p1, p2, p3, p4, maxIoU, closest),
            ArtCategory.Monster or ArtCategory.Npc or ArtCategory.Character =>
                this.RenderRigPanels(target, p1, p2, p3, p4),
            ArtCategory.Mount or ArtCategory.Boat =>
                this.RenderRidePanels(target, p1, p2, p3, p4),
            ArtCategory.Prop =>
                this.RenderPropPanels(target, p1, p2, p3, p4),
            ArtCategory.Structure =>
                this.RenderStructurePanels(target, p1, p2, p3, p4),
            ArtCategory.Biome =>
                this.RenderBiomePanels(target, p1, p2, p3, p4),
            ArtCategory.CampAsset =>
                this.RenderCampPanels(target, p1, p2, p3, p4),
            _ => ("PANEL 1", "PANEL 2", "PANEL 3", "PANEL 4"),
        };

        this.DrawChromeAndLabels(target, p1, p2, p3, p4, labels, maxIoU, closest, hasErrors, findings.Count);

        string? outDir = Path.GetDirectoryName(outputPngPath);
        if (!string.IsNullOrEmpty(outDir))
        {
            _ = Directory.CreateDirectory(outDir);
        }

        FramePicture pic = FrameReader.Read(_device.Gl, SheetWidth, SheetHeight);
        File.WriteAllBytes(outputPngPath, PngEncoder.Encode(in pic));
        return (maxIoU, closest, findings);
    }

    private (string, string, string, string) RenderItemPanels(
        CompiledTarget target,
        RectangleF p1,
        RectangleF p2,
        RectangleF p3,
        RectangleF p4,
        float? maxIoU,
        string? closest)
    {
        CompiledItemVectorArt item = target.Item!;
        CompiledItemVectorArt silhouette = GetSilhouetteItem(target);

        // Panel 1: Native HUD sizes (54px hotbar, 44px bag, 36px, 24px, 16px) + 160px detail
        _geometry.Begin(_screen);
        _geometry.FillRectangle(p1, s_hudSlot);
        DrawSlot(_geometry, item, new Vector2(p1.X + 48f, p1.Y + 95f), 54f);
        DrawSlot(_geometry, item, new Vector2(p1.X + 114f, p1.Y + 95f), 44f);
        DrawSlot(_geometry, item, new Vector2(p1.X + 170f, p1.Y + 95f), 36f);
        DrawSlot(_geometry, item, new Vector2(p1.X + 216f, p1.Y + 95f), 24f);
        DrawSlot(_geometry, item, new Vector2(p1.X + 252f, p1.Y + 95f), 16f);
        DrawSlot(_geometry, item, new Vector2(p1.X + 455f, p1.Y + 175f), 180f);
        _geometry.End();

        // Panel 2: Solid-black silhouette (44px & 170px)
        _geometry.Begin(_screen);
        _geometry.FillRectangle(p2, s_paper);
        VectorRigRenderer.DrawItemIcon(_geometry, silhouette, new Vector2(p2.X + 120f, p2.Y + 170f), 44f);
        VectorRigRenderer.DrawItemIcon(_geometry, silhouette, new Vector2(p2.X + 390f, p2.Y + 170f), 170f);
        _geometry.End();

        // Panel 3: ADR-051 3x ground drop on Grass, Stone, Snow
        this.BeginPixelPanel(p3, 3, s_grass);
        int lw = _pixelPanel.LowWidth;
        int lh = _pixelPanel.LowHeight;
        _geometry.FillRectangle(new RectangleF(lw / 3f, 0f, lw / 3f, lh), s_stone);
        _geometry.FillRectangle(new RectangleF(lw * 2f / 3f, 0f, lw / 3f, lh), s_snow);
        DrawGroundShadow(_geometry, new Vector2(lw / 6f, lh * 0.62f), 9f, 3f);
        DrawGroundShadow(_geometry, new Vector2(lw / 2f, lh * 0.62f), 9f, 3f);
        DrawGroundShadow(_geometry, new Vector2(lw * 5f / 6f, lh * 0.62f), 9f, 3f);
        VectorRigRenderer.DrawItemIcon(_geometry, item, new Vector2(lw / 6f, lh * 0.56f), 24f);
        VectorRigRenderer.DrawItemIcon(_geometry, item, new Vector2(lw / 2f, lh * 0.56f), 24f);
        VectorRigRenderer.DrawItemIcon(_geometry, item, new Vector2(lw * 5f / 6f, lh * 0.56f), 24f);
        this.EndPixelPanel();

        // Panel 4: ADR-051 3x base_hero wearing or holding the item (or UI badge scale if UI icon)
        this.BeginPixelPanel(p4, 3, s_grass);
        CompiledVectorRig? hero = target.Library.DefaultCharacterRig;
        if (hero is not null && target.Category == ArtCategory.WeaponOrTool)
        {
            VisualEquipmentLoadout load = new(0, 0, 0, 0, (ushort)item.ItemId, 0, 0);
            VectorRigRenderer.DrawEntityRig(
                _geometry, hero, new Vector2(52f, 76f), Direction8.South, "idle", 0f, false,
                equippedItem: item, equipment: load, art: target.Library);
            VectorRigRenderer.DrawEntityRig(
                _geometry, hero, new Vector2(106f, 76f), Direction8.East, "idle", 0f, false,
                equippedItem: item, equipment: load, art: target.Library);
            VectorRigRenderer.DrawEntityRig(
                _geometry, hero, new Vector2(160f, 76f), Direction8.East, "attack", 0.55f, true,
                equippedItem: item, equipment: load, art: target.Library);
        }
        else if (hero is not null && target.Category == ArtCategory.Armor)
        {
            VisualEquipmentLoadout load = ResolveArmorLoadout(target);
            VectorRigRenderer.DrawEntityRig(
                _geometry, hero, new Vector2(52f, 76f), Direction8.South, "idle", 0f, false, equipment: load, art: target.Library);
            VectorRigRenderer.DrawEntityRig(
                _geometry, hero, new Vector2(106f, 76f), Direction8.East, "idle", 0f, false, equipment: load, art: target.Library);
            VectorRigRenderer.DrawEntityRig(
                _geometry, hero, new Vector2(160f, 76f), Direction8.North, "idle", 0f, false, equipment: load, art: target.Library);
        }
        else if (hero is not null)
        {
            VectorRigRenderer.DrawEntityRig(_geometry, hero, new Vector2(68f, 76f), Direction8.South, "idle", 0f, false, art: target.Library);
            VectorRigRenderer.DrawItemIcon(_geometry, item, new Vector2(138f, 52f), 28f);
        }

        this.EndPixelPanel();

        string p2Label = maxIoU is float iou
            ? string.Create(CultureInfo.InvariantCulture, $"SILHOUETTE (44px IoU {iou:P1} vs {closest})")
            : "SILHOUETTE (44px & 170px)";
        string p4Label = target.Category == ArtCategory.Armor
            ? "IN-WORLD 3x: WORN ON BASE_HERO (S / E / N)"
            : target.Category == ArtCategory.WeaponOrTool
                ? "IN-WORLD 3x: HELD BY BASE_HERO (S / E / ATTACK)"
                : "IN-WORLD 3x: SCALE VS BASE_HERO";
        return ("HUD NATIVE: 54 / 44 / 36 / 24 / 16px + ZOOM", p2Label, "IN-WORLD 3x: GROUND DROP (GRASS / STONE / SNOW)", p4Label);
    }

    private (string, string, string, string) RenderRigPanels(CompiledTarget target, RectangleF p1, RectangleF p2, RectangleF p3, RectangleF p4)
    {
        CompiledVectorRig rig = target.Rig!;
        CompiledVectorRig sil = GetSilhouetteRig(target);
        CompiledVectorRig? hero = target.Library.DefaultCharacterRig;
        int scale = rig.WorldHeight > 70f ? 2 : 3;

        // Panel 1: South, East, North idle
        this.BeginPixelPanel(p1, scale, s_grass);
        float y = _pixelPanel.LowHeight * 0.78f;
        float shadowR = rig.WorldHeight > 50f ? 18f : 7f;
        DrawGroundShadow(_geometry, new Vector2(_pixelPanel.LowWidth * 0.22f, y), shadowR, shadowR * 0.30f);
        DrawGroundShadow(_geometry, new Vector2(_pixelPanel.LowWidth * 0.50f, y), shadowR, shadowR * 0.30f);
        DrawGroundShadow(_geometry, new Vector2(_pixelPanel.LowWidth * 0.78f, y), shadowR, shadowR * 0.30f);
        VectorRigRenderer.DrawEntityRig(
            _geometry, rig, new Vector2(_pixelPanel.LowWidth * 0.22f, y), Direction8.South, "idle", 0.2f, false, art: target.Library);
        VectorRigRenderer.DrawEntityRig(
            _geometry, rig, new Vector2(_pixelPanel.LowWidth * 0.50f, y), Direction8.East, "idle", 0.2f, false, art: target.Library);
        VectorRigRenderer.DrawEntityRig(
            _geometry, rig, new Vector2(_pixelPanel.LowWidth * 0.78f, y), Direction8.North, "idle", 0.2f, false, art: target.Library);
        this.EndPixelPanel();

        bool isNpc = target.Category == ArtCategory.Npc;

        // Panel 2: Walk & Work (NPC) or Attack / Phase2 / Enraged (Monster) on Stone
        this.BeginPixelPanel(p2, scale, s_stone);
        string actClip = rig.TryGetAnimation("attack", out _) ? "attack" : "idle";
        string walkClip = rig.TryGetAnimation("walk", out _) ? "walk" : "idle";
        DrawGroundShadow(_geometry, new Vector2(_pixelPanel.LowWidth * 0.22f, y), shadowR, shadowR * 0.30f);
        DrawGroundShadow(_geometry, new Vector2(_pixelPanel.LowWidth * 0.52f, y), shadowR, shadowR * 0.30f);
        DrawGroundShadow(_geometry, new Vector2(_pixelPanel.LowWidth * 0.80f, y), shadowR, shadowR * 0.30f);
        VectorRigRenderer.DrawEntityRig(
            _geometry, rig, new Vector2(_pixelPanel.LowWidth * 0.22f, y), Direction8.East, walkClip, 0.35f, true, art: target.Library);
        if (isNpc)
        {
            VectorRigRenderer.DrawEntityRig(
                _geometry, rig, new Vector2(_pixelPanel.LowWidth * 0.52f, y), Direction8.East, "idle", 0.36f, true, art: target.Library);
            VectorRigRenderer.DrawEntityRig(
                _geometry, rig, new Vector2(_pixelPanel.LowWidth * 0.80f, y), Direction8.South, "idle", 0.78f, true, art: target.Library);
        }
        else
        {
            RigOverlay p2Overlay = target.Category == ArtCategory.Monster ? RigOverlay.BossPhaseTwo : RigOverlay.None;
            RigOverlay p2Rage = target.Category == ArtCategory.Monster ? RigOverlay.Rage : RigOverlay.None;
            VectorRigRenderer.DrawEntityRig(
                _geometry, rig, new Vector2(_pixelPanel.LowWidth * 0.52f, y), Direction8.East, actClip, 0.45f, true,
                overlays: p2Overlay, art: target.Library);
            VectorRigRenderer.DrawEntityRig(
                _geometry, rig, new Vector2(_pixelPanel.LowWidth * 0.80f, y), Direction8.South, actClip, 0.70f, true,
                overlays: p2Rage, overlayTime: 0.4f, art: target.Library);
        }

        this.EndPixelPanel();

        // Panel 3: Silhouettes (S, E, N)
        this.BeginPixelPanel(p3, scale, s_paper);
        string silClip = sil.Look is not null && !sil.TryGetAnimation("sleep", out _) ? "sleep" : "idle";
        VectorRigRenderer.DrawEntityRig(_geometry, sil, new Vector2(_pixelPanel.LowWidth * 0.22f, y), Direction8.South, silClip, 0f, false);
        VectorRigRenderer.DrawEntityRig(_geometry, sil, new Vector2(_pixelPanel.LowWidth * 0.50f, y), Direction8.East, silClip, 0f, false);
        VectorRigRenderer.DrawEntityRig(_geometry, sil, new Vector2(_pixelPanel.LowWidth * 0.78f, y), Direction8.North, silClip, 0f, false);
        this.EndPixelPanel();

        // Panel 4: Scale comparison vs base_hero + HUD portrait
        this.BeginPixelPanel(p4, scale, s_grass);
        if (hero is not null)
        {
            DrawGroundShadow(_geometry, new Vector2(_pixelPanel.LowWidth * 0.25f, y), 7f, 2.2f);
            VectorRigRenderer.DrawEntityRig(
                _geometry, hero, new Vector2(_pixelPanel.LowWidth * 0.25f, y), Direction8.South, "idle", 0f, false, art: target.Library);
        }

        DrawGroundShadow(_geometry, new Vector2(_pixelPanel.LowWidth * 0.56f, y), shadowR, shadowR * 0.30f);
        VectorRigRenderer.DrawEntityRig(
            _geometry, rig, new Vector2(_pixelPanel.LowWidth * 0.56f, y), Direction8.South, "idle", 0f, false, art: target.Library);
        this.EndPixelPanel();

        _geometry.Begin(_screen);
        RectangleF portBox = new(p4.X + 440f, p4.Y + 75f, 130f, 130f);
        _geometry.FillRectangle(portBox, s_hudSlot);
        CompiledVectorRig portraitRig = isNpc ? rig.Bust() : rig;
        VectorRigRenderer.DrawPortraitRig(
            _geometry, portraitRig, new Vector2(portBox.X + 65f, portBox.Y + 65f), 116f, Direction8.South, art: target.Library);
        _geometry.End();

        string p2Title = isNpc
            ? $"IN-WORLD {scale}x: WALK / SIDE WORK (.36) / SOUTH WORK (.78)"
            : $"IN-WORLD {scale}x: WALK / ATTACK (.45) / SOUTH ACT (.70)";
        return (
            $"IN-WORLD {scale}x: SOUTH / EAST / NORTH (IDLE)",
            p2Title,
            $"SILHOUETTES {scale}x: SOUTH / EAST / NORTH",
            $"SCALE VS BASE_HERO + 116px HUD PORTRAIT");
    }

    private (string, string, string, string) RenderRidePanels(CompiledTarget target, RectangleF p1, RectangleF p2, RectangleF p3, RectangleF p4)
    {
        CompiledRideArt ride = target.Ride!;
        CompiledRideArt sil = GetSilhouetteRide(target);
        CompiledVectorRig? hero = target.Library.DefaultCharacterRig;
        bool isBoat = target.Category == ArtCategory.Boat;
        ColorRgba ground = isBoat ? s_water : s_grass;
        int scale = isBoat ? 2 : 3;

        string idleClip = isBoat && !ride.Behind.TryGetAnimation("idle", out _) && ride.Behind.TryGetAnimation("fill", out _)
            ? "fill"
            : "idle";
        float idleTime = idleClip == "fill" ? 0.5f : 0f;

        // Panel 1: South & North with hero seated
        this.BeginPixelPanel(p1, scale, ground);
        float y = _pixelPanel.LowHeight * 0.76f;
        if (!isBoat)
        {
            DrawGroundShadow(_geometry, new Vector2(_pixelPanel.LowWidth * 0.30f, y), 10f, 3.2f);
            DrawGroundShadow(_geometry, new Vector2(_pixelPanel.LowWidth * 0.70f, y), 10f, 3.2f);
        }

        RidePreviewPainter.DrawRide(_geometry, ride, hero, new Vector2(_pixelPanel.LowWidth * 0.30f, y), Direction8.South, idleClip, idleTime);
        RidePreviewPainter.DrawRide(_geometry, ride, hero, new Vector2(_pixelPanel.LowWidth * 0.70f, y), Direction8.North, idleClip, idleTime);
        this.EndPixelPanel();

        // Panel 2: East idle & East run/walk
        this.BeginPixelPanel(p2, scale, ground);
        string moveClip = ride.Behind.TryGetAnimation("run", out _)
            ? "run"
            : (ride.Behind.TryGetAnimation("walk", out _) ? "walk" : idleClip);
        float moveTime = moveClip == "fill" ? 1.0f : 0.25f;
        if (!isBoat)
        {
            DrawGroundShadow(_geometry, new Vector2(_pixelPanel.LowWidth * 0.28f, y), 16f, 3.6f);
            DrawGroundShadow(_geometry, new Vector2(_pixelPanel.LowWidth * 0.72f, y), 16f, 3.6f);
        }

        RidePreviewPainter.DrawRide(_geometry, ride, hero, new Vector2(_pixelPanel.LowWidth * 0.28f, y), Direction8.East, idleClip, idleTime);
        RidePreviewPainter.DrawRide(_geometry, ride, hero, new Vector2(_pixelPanel.LowWidth * 0.72f, y), Direction8.East, moveClip, moveTime);
        this.EndPixelPanel();

        // Panel 3: Silhouettes
        this.BeginPixelPanel(p3, scale, s_paper);
        RidePreviewPainter.DrawRide(
            _geometry, sil, null, new Vector2(_pixelPanel.LowWidth * 0.22f, y), Direction8.South, idleClip, idleTime, silhouette: true);
        RidePreviewPainter.DrawRide(
            _geometry, sil, null, new Vector2(_pixelPanel.LowWidth * 0.54f, y), Direction8.East, idleClip, idleTime, silhouette: true);
        RidePreviewPainter.DrawRide(
            _geometry, sil, null, new Vector2(_pixelPanel.LowWidth * 0.84f, y), Direction8.North, idleClip, idleTime, silhouette: true);
        this.EndPixelPanel();

        // Panel 4: Unmounted side view + hero standing beside
        this.BeginPixelPanel(p4, scale, ground);
        if (hero is not null)
        {
            DrawGroundShadow(_geometry, new Vector2(_pixelPanel.LowWidth * 0.22f, y), 7f, 2.2f);
            VectorRigRenderer.DrawEntityRig(
                _geometry, hero, new Vector2(_pixelPanel.LowWidth * 0.22f, y), Direction8.South, "idle", 0f, false, art: target.Library);
        }

        if (!isBoat)
        {
            DrawGroundShadow(_geometry, new Vector2(_pixelPanel.LowWidth * 0.62f, y), 16f, 3.6f);
        }

        RidePreviewPainter.DrawRide(_geometry, ride, null, new Vector2(_pixelPanel.LowWidth * 0.62f, y), Direction8.East, idleClip, idleTime);
        this.EndPixelPanel();

        string actorRole = isBoat ? "ABOARD" : "ASTRIDE";
        return (
            $"IN-WORLD {scale}x: SOUTH & NORTH ({actorRole})",
            $"IN-WORLD {scale}x: EAST IDLE & {moveClip.ToUpperInvariant()} ({actorRole})",
            $"SILHOUETTES {scale}x: SOUTH / EAST / NORTH",
            $"IN-WORLD {scale}x: BASE_HERO SCALE + UNMOUNTED SIDE");
    }

    private (string, string, string, string) RenderPropPanels(CompiledTarget target, RectangleF p1, RectangleF p2, RectangleF p3, RectangleF p4)
    {
        CompiledPropArt prop = target.Prop!;
        CompiledPropArt sil = GetSilhouetteProp(target);
        CompiledVectorRig? hero = target.Library.DefaultCharacterRig;
        float propScale = prop.DesignRadius <= 12f ? 1.5f : 1.0f;
        int scale = prop.HasCanopy ? 2 : 3;

        // Panel 1: Variant 0 & Variant 1 on Grass
        this.BeginPixelPanel(p1, scale, s_grass);
        float y = _pixelPanel.LowHeight * 0.80f;
        CompiledShapeDrawer.DrawProp(_geometry, prop, new Vector2(_pixelPanel.LowWidth * 0.30f, y), propScale, variantIndex: 0);
        CompiledShapeDrawer.DrawProp(_geometry, prop, new Vector2(_pixelPanel.LowWidth * 0.70f, y), propScale, variantIndex: 1);
        this.EndPixelPanel();

        // Panel 2: Variant 2 on Snow + Cut Remnant
        this.BeginPixelPanel(p2, scale, s_snow);
        CompiledShapeDrawer.DrawProp(_geometry, prop, new Vector2(_pixelPanel.LowWidth * 0.34f, y), propScale, variantIndex: 2);
        CompiledShapeDrawer.DrawPropRemnant(_geometry, prop, new Vector2(_pixelPanel.LowWidth * 0.74f, y), propScale, variantIndex: 0);
        this.EndPixelPanel();

        // Panel 3: Silhouette
        this.BeginPixelPanel(p3, scale, s_paper);
        CompiledShapeDrawer.DrawProp(_geometry, sil, new Vector2(_pixelPanel.LowWidth * 0.50f, y), propScale, variantIndex: 0, silhouette: true);
        this.EndPixelPanel();

        // Panel 4: Scale vs base_hero
        this.BeginPixelPanel(p4, scale, s_grass);
        if (hero is not null)
        {
            VectorRigRenderer.DrawEntityRig(
                _geometry, hero, new Vector2(_pixelPanel.LowWidth * 0.25f, y),
                Direction8.South, "idle", 0f, false, art: target.Library);
        }

        CompiledShapeDrawer.DrawProp(_geometry, prop, new Vector2(_pixelPanel.LowWidth * 0.62f, y), propScale, variantIndex: 0);
        this.EndPixelPanel();

        return (
            $"IN-WORLD {scale}x: VARIANTS 0 & 1 (GRASS)",
            $"IN-WORLD {scale}x: VARIANT 2 (SNOW) + REMNANT STUMP",
            $"SILHOUETTE {scale}x: READABILITY",
            $"IN-WORLD {scale}x: SCALE VS BASE_HERO");
    }

    private (string, string, string, string) RenderStructurePanels(CompiledTarget target, RectangleF p1, RectangleF p2, RectangleF p3, RectangleF p4)
    {
        CompiledStructureArt s = target.Structure!;
        CompiledStructureArt sil = GetSilhouetteStructure(target);
        CompiledVectorRig? hero = target.Library.DefaultCharacterRig;
        int scale = s.IsMultiTile ? 3 : 4;
        float tilePx = 32f;

        // Panel 1: Grass placement
        this.BeginPixelPanel(p1, scale, s_grass);
        Vector2 origin = new(
            (_pixelPanel.LowWidth - (s.FootprintWidth * tilePx)) * 0.5f,
            (_pixelPanel.LowHeight - (s.FootprintHeight * tilePx)) * 0.5f);
        CompiledShapeDrawer.DrawStructure(_geometry, origin, 1f, s.Shapes);
        this.EndPixelPanel();

        // Panel 2: Stone floor / Open or Alternate Facing
        this.BeginPixelPanel(p2, scale, s_stone);
        CompiledVectorShape[] alt = s.OpenShapes.Length > 0 ? s.OpenShapes : (s.HasFacings ? s.NorthShapes : s.Shapes);
        CompiledShapeDrawer.DrawStructure(_geometry, origin, 1f, alt);
        this.EndPixelPanel();

        // Panel 3: Silhouette
        this.BeginPixelPanel(p3, scale, s_paper);
        CompiledShapeDrawer.DrawStructure(_geometry, origin, 1f, sil.Shapes, silhouette: true);
        this.EndPixelPanel();

        // Panel 4: Scale vs base_hero
        this.BeginPixelPanel(p4, scale, s_grass);
        Vector2 structOrigin = new(
            (_pixelPanel.LowWidth * 0.55f) - (s.FootprintWidth * tilePx * 0.5f),
            (_pixelPanel.LowHeight - (s.FootprintHeight * tilePx)) * 0.5f);
        CompiledShapeDrawer.DrawStructure(_geometry, structOrigin, 1f, s.Shapes);
        if (hero is not null)
        {
            Vector2 heroPos = new(_pixelPanel.LowWidth * 0.25f, structOrigin.Y + (s.FootprintHeight * tilePx));
            VectorRigRenderer.DrawEntityRig(_geometry, hero, heroPos, Direction8.South, "idle", 0f, false, art: target.Library);
        }

        this.EndPixelPanel();

        string p2Title = s.OpenShapes.Length > 0 ? "OPEN STATE (STONE FLOOR)" : (s.HasFacings ? "NORTH FACING (STONE FLOOR)" : "STONE FLOOR CONTEXT");
        return (
            $"IN-WORLD {scale}x: DEFAULT ({s.FootprintWidth}x{s.FootprintHeight} TILE)",
            $"IN-WORLD {scale}x: {p2Title}",
            $"SILHOUETTE {scale}x: STRUCTURE MASS",
            $"IN-WORLD {scale}x: SCALE VS BASE_HERO");
    }

    private (string, string, string, string) RenderBiomePanels(CompiledTarget target, RectangleF p1, RectangleF p2, RectangleF p3, RectangleF p4)
    {
        CompiledBiomeArt biome = target.Biome!;
        CompiledVectorRig? hero = target.Library.DefaultCharacterRig;

        // Panel 1: 6x4 tiled biome patch
        this.BeginPixelPanel(p1, 3, biome.GroundColor);
        int idx = 0;
        for (int ty = 0; ty < 4; ty++)
        {
            for (int tx = 0; tx < 7; tx++)
            {
                if ((tx + (ty * 3)) % 2 == 0)
                {
                    CompiledShapeDrawer.DrawBiomeTile(_geometry, biome, new Vector2(tx * 32f, ty * 32f), 32f, idx++);
                }
            }
        }

        this.EndPixelPanel();

        // Panel 2: Zoomed [0..32] detail variants
        this.BeginPixelPanel(p2, 4, biome.GroundColor);
        int shown = Math.Min(4, Math.Max(1, biome.DetailVariants.Length));
        for (int i = 0; i < shown; i++)
        {
            CompiledShapeDrawer.DrawBiomeTile(_geometry, biome, new Vector2(10f + (i * 36f), 22f), 32f, i);
        }

        this.EndPixelPanel();

        // Panel 3: Stepped broken-stone cliff ledge & strata preview
        this.BeginPixelPanel(p3, 3, biome.GroundColor);
        int lw = _pixelPanel.LowWidth;
        int lh = _pixelPanel.LowHeight;
        _geometry.FillRectangle(new RectangleF(0f, 0f, lw, 42f), biome.GroundColor);
        CompiledShapeDrawer.DrawBiomeTile(_geometry, biome, new Vector2(20f, 8f), 32f, 0);
        CompiledShapeDrawer.DrawBiomeTile(_geometry, biome, new Vector2(136f, 8f), 32f, 1);

        ColorRgba lipColor = LightenColor(biome.CliffBase, 24);
        int[] colStarts = [0, 32, 68, 102, 138, 172, lw];
        int[] lipOffsets = [0, -2, 1, -1, 2, 0];
        for (int c = 0; c < 6; c++)
        {
            float cx = colStarts[c];
            float cw = colStarts[c + 1] - cx;
            float topY = 41f + lipOffsets[c];
            _geometry.FillRectangle(new RectangleF(cx, topY, cw, 3f), lipColor);
            _geometry.FillRectangle(new RectangleF(cx, topY + 3f, cw, 76f - (topY + 3f)), biome.CliffBase);
            _geometry.FillRectangle(new RectangleF(cx, 53f + (c % 2), cw, 5f), biome.CliffStrata);
            _geometry.FillRectangle(new RectangleF(cx, 65f - (c % 2), cw, 3f), biome.CliffStrata);
            if (c > 0)
            {
                _geometry.FillRectangle(new RectangleF(cx - 1f, topY + 3f, 2f, 76f - (topY + 3f)), biome.CliffShadow);
            }
        }

        _geometry.FillRectangle(new RectangleF(0f, 76f, lw, lh - 76f), biome.GroundColor);
        _geometry.FillRectangle(new RectangleF(0f, 76f, lw, 8f), biome.CliffShadow);
        this.EndPixelPanel();

        // Panel 4: base_hero standing in the biome
        this.BeginPixelPanel(p4, 3, biome.GroundColor);
        CompiledShapeDrawer.DrawBiomeTile(_geometry, biome, new Vector2(36f, 42f), 32f, 0);
        CompiledShapeDrawer.DrawBiomeTile(_geometry, biome, new Vector2(128f, 48f), 32f, 1);
        if (hero is not null)
        {
            VectorRigRenderer.DrawEntityRig(_geometry, hero, new Vector2(102f, 76f), Direction8.South, "idle", 0f, false, art: target.Library);
        }

        this.EndPixelPanel();

        return (
            "IN-WORLD 3x: TILED GROUND + SCATTERED DETAILS",
            "IN-WORLD 4x: INDIVIDUAL [0..32] DETAIL VARIANTS",
            "IN-WORLD 3x: CLIFF LEDGE & STRATA PREVIEW",
            "IN-WORLD 3x: BASE_HERO IN BIOME");
    }

    private (string, string, string, string) RenderCampPanels(CompiledTarget target, RectangleF p1, RectangleF p2, RectangleF p3, RectangleF p4)
    {
        CompiledItemVectorArt camp = target.Item!;
        CompiledItemVectorArt sil = GetSilhouetteItem(target);
        CompiledVectorRig? hero = target.Library.DefaultCharacterRig;

        // Panel 1: Grass with base_hero for scale
        this.BeginPixelPanel(p1, 2, s_grass);
        CompiledShapeDrawer.DrawShapes(_geometry, camp.Shapes, new Vector2(_pixelPanel.LowWidth * 0.60f, _pixelPanel.LowHeight * 0.78f), 1f, false);
        if (hero is not null)
        {
            VectorRigRenderer.DrawEntityRig(
                _geometry, hero, new Vector2(_pixelPanel.LowWidth * 0.24f, _pixelPanel.LowHeight * 0.78f),
                Direction8.South, "idle", 0f, false, art: target.Library);
        }

        this.EndPixelPanel();

        // Panel 2: Close-up 3x pixel grid
        this.BeginPixelPanel(p2, 3, s_grass);
        CompiledShapeDrawer.DrawShapes(_geometry, camp.Shapes, new Vector2(_pixelPanel.LowWidth * 0.48f, _pixelPanel.LowHeight * 0.78f), 1f, false);
        this.EndPixelPanel();

        // Panel 3: Silhouette
        this.BeginPixelPanel(p3, 2, s_paper);
        CompiledShapeDrawer.DrawShapes(_geometry, sil.Shapes, new Vector2(_pixelPanel.LowWidth * 0.50f, _pixelPanel.LowHeight * 0.78f), 1f, true);
        this.EndPixelPanel();

        // Panel 4: Dusk mood
        this.BeginPixelPanel(p4, 2, s_duskGrass);
        CompiledShapeDrawer.DrawShapes(_geometry, camp.Shapes, new Vector2(_pixelPanel.LowWidth * 0.56f, _pixelPanel.LowHeight * 0.78f), 1f, false);
        if (hero is not null)
        {
            VectorRigRenderer.DrawEntityRig(
                _geometry, hero, new Vector2(_pixelPanel.LowWidth * 0.24f, _pixelPanel.LowHeight * 0.78f),
                Direction8.East, "idle", 0f, false, art: target.Library);
        }

        this.EndPixelPanel();

        return (
            "IN-WORLD 2x: CAMP + BASE_HERO SCALE",
            "IN-WORLD 3x: PIXEL-GRID CLOSE-UP",
            "SILHOUETTE 2x: CAMP MASS",
            "IN-WORLD 2x: DUSK CAMP MOOD");
    }

    private void BeginPixelPanel(RectangleF panel, int pixelScale, ColorRgba clear)
    {
        _pixelPanel.Begin((int)panel.X, (int)panel.Y, (int)panel.Width, (int)panel.Height, SheetHeight, pixelScale, clear);
        _geometry.MinLineThickness = ArtPixel;
        _geometry.Begin(_pixelPanel.Projection);
        _geometry.FillRectangle(new RectangleF(0f, 0f, _pixelPanel.LowWidth, _pixelPanel.LowHeight), clear);
    }

    private void EndPixelPanel()
    {
        _geometry.End();
        _geometry.MinLineThickness = 0f;
        _pixelPanel.BlitToScreen(SheetWidth, SheetHeight);
    }

    private void DrawChromeAndLabels(
        CompiledTarget target,
        RectangleF p1,
        RectangleF p2,
        RectangleF p3,
        RectangleF p4,
        (string L1, string L2, string L3, string L4) labels,
        float? maxIoU,
        string? closest,
        bool hasErrors,
        int findingCount)
    {
        _geometry.Begin(_screen);
        _geometry.FillRectangle(new RectangleF(0f, 0f, SheetWidth, 46f), s_headerBg);
        DrawPanelOutline(_geometry, p1);
        DrawPanelOutline(_geometry, p2);
        DrawPanelOutline(_geometry, p3);
        DrawPanelOutline(_geometry, p4);
        _geometry.End();

        _sprites.Begin(DepthSortMode.Immediate, transformMatrix: _screen);
        string title = $"{target.DisplayName.ToUpperInvariant()}  [{target.Id}]";
        _sprites.DrawOutlinedString(_fonts.Ui, title, new Vector2(18f, 12f), s_gold, s_black, 1.0f);

        string badge = maxIoU is float iou
            ? string.Create(CultureInfo.InvariantCulture, $"{target.Category}  |  IoU {iou:P1} ({closest})  |  {(hasErrors ? "FAIL" : "PASS")}")
            : $"{target.Category}  |  {(hasErrors ? "FAIL" : "PASS")} ({findingCount} notes)";
        ColorRgba badgeColor = hasErrors ? s_red : s_green;
        float badgeWidth = _fonts.Ui.MeasureString(badge, scale: 0.78f).Width;
        _sprites.DrawOutlinedString(_fonts.Ui, badge, new Vector2(SheetWidth - badgeWidth - 18f, 14f), badgeColor, s_black, 0.78f);

        DrawPanelLabel(_sprites, _fonts.Caption, labels.L1, p1);
        DrawPanelLabel(_sprites, _fonts.Caption, labels.L2, p2);
        DrawPanelLabel(_sprites, _fonts.Caption, labels.L3, p3);
        DrawPanelLabel(_sprites, _fonts.Caption, labels.L4, p4);
        _sprites.End();
    }

    private static void DrawPanelLabel(SpriteBatch sprites, BitmapFont font, string text, RectangleF panel) =>
        sprites.DrawOutlinedString(font, text, new Vector2(panel.X + 10f, panel.Y + 8f), s_white, s_black, 0.78f);

    private static void DrawPanelOutline(GeometryBatch geom, RectangleF r)
    {
        geom.DrawLine(new Vector2(r.X, r.Y), new Vector2(r.X + r.Width, r.Y), s_panelBorder, 1.5f);
        geom.DrawLine(new Vector2(r.X + r.Width, r.Y), new Vector2(r.X + r.Width, r.Y + r.Height), s_panelBorder, 1.5f);
        geom.DrawLine(new Vector2(r.X + r.Width, r.Y + r.Height), new Vector2(r.X, r.Y + r.Height), s_panelBorder, 1.5f);
        geom.DrawLine(new Vector2(r.X, r.Y + r.Height), new Vector2(r.X, r.Y), s_panelBorder, 1.5f);
    }

    private static void DrawSlot(GeometryBatch geom, CompiledItemVectorArt item, Vector2 centre, float size)
    {
        float half = size * 0.5f;
        geom.FillRectangle(new RectangleF(centre.X - half - 4f, centre.Y - half - 4f, size + 8f, size + 8f), new ColorRgba(17, 23, 36, 255));
        VectorRigRenderer.DrawItemIcon(geom, item, centre, size);
    }

    private static ColorRgba LightenColor(ColorRgba c, int delta) => new(
        (byte)Math.Clamp(c.R + delta, 0, 255),
        (byte)Math.Clamp(c.G + delta, 0, 255),
        (byte)Math.Clamp(c.B + delta, 0, 255),
        c.A);

    private static void DrawGroundShadow(GeometryBatch geom, Vector2 center, float rx, float ry)
    {
        Span<Vector2> pts = stackalloc Vector2[12];
        for (int i = 0; i < 12; i++)
        {
            float a = i * MathF.Tau / 12f;
            pts[i] = center + new Vector2(MathF.Cos(a) * rx, MathF.Sin(a) * ry);
        }

        geom.FillConvexPolygon(pts, new ColorRgba(18, 22, 40, 110));
    }

    private static VisualEquipmentLoadout ResolveArmorLoadout(CompiledTarget target)
    {
        ushort id = (ushort)target.Item!.ItemId;
        string key = target.Id.ToLowerInvariant();
        if (key.Contains("helm", StringComparison.Ordinal) || key.Contains("hood", StringComparison.Ordinal) ||
            key.Contains("hat", StringComparison.Ordinal) || key.Contains("crown", StringComparison.Ordinal) ||
            key.Contains("circlet", StringComparison.Ordinal) || key.Contains("cap", StringComparison.Ordinal))
        {
            return new VisualEquipmentLoadout(id, 0, 0, 0, 0, 0, 0);
        }

        if (key.Contains("leg", StringComparison.Ordinal) || key.Contains("greave", StringComparison.Ordinal) ||
            key.Contains("trouser", StringComparison.Ordinal) || key.Contains("pants", StringComparison.Ordinal))
        {
            return new VisualEquipmentLoadout(0, 0, id, 0, 0, 0, 0);
        }

        if (key.Contains("boot", StringComparison.Ordinal) || key.Contains("shoe", StringComparison.Ordinal) ||
            key.Contains("strider", StringComparison.Ordinal) || key.Contains("sandal", StringComparison.Ordinal))
        {
            return new VisualEquipmentLoadout(0, 0, 0, id, 0, 0, 0);
        }

        return new VisualEquipmentLoadout(0, id, 0, 0, 0, 0, 0);
    }

    private static CompiledItemVectorArt GetSilhouetteItem(CompiledTarget t)
    {
        if (t.Category is ArtCategory.UiIcon or ArtCategory.CampAsset)
        {
            _ = t.SilhouetteLibrary.TryGetUiIcon(t.Id, out CompiledItemVectorArt? icon);
            return icon!;
        }

        _ = t.SilhouetteLibrary.TryGetItem(59000U, out CompiledItemVectorArt? item);
        return item!;
    }

    private static CompiledVectorRig GetSilhouetteRig(CompiledTarget t)
    {
        if (t.Category == ArtCategory.Npc)
        {
            _ = t.SilhouetteLibrary.TryGetNpc(59000, out CompiledVectorRig? npc);
            return npc!;
        }

        if (t.Category == ArtCategory.Character)
        {
            _ = t.SilhouetteLibrary.TryGetCharacterRig($"characters/{t.Id}.cvg.json", out CompiledVectorRig? ch);
            return ch!;
        }

        _ = t.SilhouetteLibrary.TryGetMonster(59000, out CompiledVectorRig? mon);
        return mon!;
    }

    private static CompiledRideArt GetSilhouetteRide(CompiledTarget t)
    {
        _ = t.SilhouetteLibrary.TryGetRide(59000U, out CompiledRideArt? ride);
        return ride!;
    }

    private static CompiledPropArt GetSilhouetteProp(CompiledTarget t)
    {
        _ = t.SilhouetteLibrary.TryGetProp(250, out CompiledPropArt? prop);
        return prop!;
    }

    private static CompiledStructureArt GetSilhouetteStructure(CompiledTarget t)
    {
        _ = t.SilhouetteLibrary.TryGetStructure(250, out CompiledStructureArt? s);
        return s!;
    }

    public void Dispose()
    {
        _pixelPanel.Dispose();
        _fonts.Dispose();
        _sprites.Dispose();
        _geometry.Dispose();
    }
}
