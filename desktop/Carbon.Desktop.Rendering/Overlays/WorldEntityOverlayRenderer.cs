// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Maps.Building;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>
/// Screen-space overhead overlay renderer for monster/NPC/player health plates (with smooth ghost-damage trails
/// and rank badges), compact entity namepills, prop durability meters, and floating combat numbers (SRP).
/// </summary>
internal sealed class WorldEntityOverlayRenderer(LootDropTracker loot)
{
    private readonly NameplateRenderer _plates = new();
    private readonly LootLabelRenderer _lootLabels = new(loot);
    private ImpactFeelOptions _feel;

    public void DrawGeometry(
        GeometryBatch batch,
        IWorldReadModel world,
        IVectorArtLibrary? art,
        CombatFeedbackTracker feedback,
        CameraRig2D cameraRig,
        ReadOnlySpan<DamagedPropOverlayMarker> damagedProps,
        BitmapFont font,
        int viewportWidth,
        int viewportHeight,
        float animTime,
        float nightDarkness = 0f,
        ReadOnlySpan<PointLight> lights = default,
        bool showRealmTitles = true,
        BuildingGrid? buildings = null,
        HousesInView? interiorHouses = null,
        int activeBuilding = -1,
        ImpactFeelOptions feel = default,
        bool showCombatNumbers = true,
        GameFontSet? fontSet = null,
        bool staticShapes = false,
        RectangleF heroBadge = default)
    {
        _feel = feel;
        PropBarRenderer.DrawGeometry(batch, cameraRig, damagedProps, viewportWidth, viewportHeight, buildings, interiorHouses, activeBuilding);
        _plates.Placed.Layout(world, art, feedback, cameraRig, font, fontSet, viewportWidth, viewportHeight, animTime, nightDarkness, lights, showRealmTitles, buildings, interiorHouses, activeBuilding, heroBadge, feel.ReduceMotion);
        _plates.DrawGeometry(batch, animTime, feel.ReduceFlashes);
        _lootLabels.Layout(font, fontSet, cameraRig, world, buildings, interiorHouses, activeBuilding, animTime, feel.ReduceMotion);
        _lootLabels.DrawGeometry(batch, font, fontSet, world);
        if (showCombatNumbers)
        {
            CombatTextRenderer.DrawGeometry(batch, feedback.Texts, cameraRig, feel, staticShapes);
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldReadModel world,
        CombatFeedbackTracker feedback,
        CameraRig2D cameraRig,
        bool showCombatNumbers = true,
        GameFontSet? fontSet = null)
    {
        _plates.DrawText(spriteBatch);
        _lootLabels.DrawText(spriteBatch, font, fontSet, world);
        if (showCombatNumbers)
        {
            CombatTextRenderer.DrawText(spriteBatch, fontSet?.Numeric ?? font, feedback.Texts, cameraRig, _feel);
        }
    }
}
