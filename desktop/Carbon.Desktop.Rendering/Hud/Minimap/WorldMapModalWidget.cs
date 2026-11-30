// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Fonts;
using Carbon.Desktop.Rendering.UiSkin;
using Carbon.Desktop.Rendering.VectorArt;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;

namespace Carbon.Desktop.Rendering.Hud.Minimap;

/// <summary>
/// Full-size interactive World Map modal displaying all explored terrain chunks, permanent POIs, live AoI actors,
/// last death location, and named player-chosen waypoint pins with directional navigation activation and deletion.
/// </summary>
internal sealed class WorldMapModalWidget : IDisposable
{
    private static readonly ColorRgba s_backdropScrim = new(4, 6, 12, 165);
    private static readonly ColorRgba s_fogBackground = new(10, 14, 22, 255);
    private static readonly ColorRgba s_chunkGridColor = new(38, 48, 66, 95);
    private static readonly ColorRgba s_statusStripBg = new(10, 13, 20, 212);
    private static readonly ColorRgba s_playerArrowOutline = new(12, 16, 24, 255);
    private static readonly ColorRgba s_playerArrowFill = new(255, 255, 255, 255);
    private static readonly ColorRgba s_village = new(234, 179, 8, 255);

    private readonly WorldMapAtlasCache _atlasCache;
    private readonly WorldMapInputController _input = new();
    private Vector2 _lastMouseCanvas;
    private bool _disposed;

    public WorldMapModalWidget(IGraphicsDevice device) =>
        _atlasCache = new WorldMapAtlasCache(device ?? throw new ArgumentNullException(nameof(device)));

    /// <summary>Gets whether <paramref name="mousePos"/> falls inside the modal window.</summary>
    public static bool ContainsPoint(Vector2 mousePos, int viewportWidth, int viewportHeight) =>
        WorldMapLayout.Compute(viewportWidth, viewportHeight).Window.Contains(mousePos);

    /// <summary>Gets whether <paramref name="mousePos"/> hits the modal header close button.</summary>
    public static bool TryHitTestCloseButton(Vector2 mousePos, int viewportWidth, int viewportHeight) =>
        WorldMapLayout.Compute(viewportWidth, viewportHeight).CloseButton.Contains(mousePos);

    /// <summary>Handles mouse wheel over the World Map viewport (zoom) or pin list sidebar (scroll).</summary>
    public static bool HandleScrollWheel(
        int delta,
        Vector2 mousePos,
        WorldMapUiState state,
        ExploredMapArchive archive,
        int viewportWidth,
        int viewportHeight) =>
        WorldMapInputController.HandleScrollWheel(delta, mousePos, state, archive, viewportWidth, viewportHeight);

    /// <summary>
    /// Updates pan dragging and processes left/right clicks across the toolbar, map canvas, inspector, and pin list.
    /// Returns <see langword="false"/> if the modal requested closing (close button or backdrop click).
    /// </summary>
    public bool HandleInput(
        Vector2 mouseCanvas,
        bool leftClickPressed,
        bool leftMouseDown,
        bool rightClickPressed,
        WorldMapUiState state,
        ExploredMapArchive archive,
        IWorldTerrainView world,
        int viewportWidth,
        int viewportHeight)
    {
        _lastMouseCanvas = mouseCanvas;
        return _input.HandleInput(mouseCanvas, leftClickPressed, leftMouseDown, rightClickPressed, state, archive, world, viewportWidth, viewportHeight);
    }

    /// <summary>Commits edited draft name back to the active pin when typing.</summary>
    public static void SyncDraftNameLive(WorldMapUiState state, ExploredMapArchive archive) =>
        WorldMapInputController.SyncDraftNameLive(state, archive);

    /// <summary>Pass 1: dark backdrop scrim, modal window frame, buttons, explored chunk atlas, and sidebar cards.</summary>
    public void DrawSkin(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        Matrix4x4 screenProj,
        CarbonUiSkin skin,
        IWorldReadModel world,
        ExploredMapArchive archive,
        WorldMapUiState state,
        int viewportWidth,
        int viewportHeight,
        Vector2 mouseCanvas)
    {
        _lastMouseCanvas = mouseCanvas;
        WorldMapLayout layout = WorldMapLayout.Compute(viewportWidth, viewportHeight);
        float tileSize = MathF.Max(1f, world.ChunkWorld.TileSize);
        if (!state.HasInitializedView)
        {
            Vector2 pt = world.LocalPlayerInterpolatedPosition / tileSize;
            state.CenterOnTile(pt.X, pt.Y);
        }

        geometryBatch.Begin(screenProj);
        geometryBatch.FillRectangle(new RectangleF(0f, 0f, viewportWidth, viewportHeight), s_backdropScrim);
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        skin.DrawWindow(spriteBatch, in layout.Window, CarbonUiPalette.BorderOuter);

        // Toolbar buttons
        bool browseActive = state.ArmedPinIcon is null;
        skin.DrawButton(spriteBatch, in layout.BrowseModeButton,
            browseActive ? CarbonUiPalette.SlotSelectedFill : (layout.BrowseModeButton.Contains(mouseCanvas) ? CarbonUiPalette.SlotHoverFill : CarbonUiPalette.SlotFill),
            browseActive ? CarbonUiPalette.BorderActive : CarbonUiPalette.BorderSubtle);

        for (int i = 0; i < WorldMapLayout.PinIconCount; i++)
        {
            RectangleF rect = layout.GetPinToolButton(i);
            bool active = state.ArmedPinIcon == (MapPinIcon)i;
            bool hover = rect.Contains(mouseCanvas);
            skin.DrawButton(spriteBatch, in rect,
                active ? CarbonUiPalette.SlotSelectedFill : (hover ? CarbonUiPalette.SlotHoverFill : CarbonUiPalette.SlotFill),
                active ? MapPinGlyphs.GetPinColor((MapPinIcon)i) : CarbonUiPalette.BorderSubtle);
        }

        DrawToolbarButtonSkin(spriteBatch, skin, in layout.CenterButton, mouseCanvas, active: false);
        DrawToolbarButtonSkin(spriteBatch, skin, in layout.ZoomOutButton, mouseCanvas, active: false);
        DrawToolbarButtonSkin(spriteBatch, skin, in layout.ZoomInButton, mouseCanvas, active: false);
        DrawToolbarButtonSkin(spriteBatch, skin, in layout.FilterMonstersButton, mouseCanvas, state.ShowMonsters);
        DrawToolbarButtonSkin(spriteBatch, skin, in layout.FilterLandmarksButton, mouseCanvas, state.ShowLandmarks);
        DrawToolbarButtonSkin(spriteBatch, skin, in layout.FilterPinsButton, mouseCanvas, state.ShowPins);
        skin.DrawButton(spriteBatch, in layout.CloseButton,
            layout.CloseButton.Contains(mouseCanvas) ? CarbonUiPalette.DangerFill : CarbonUiPalette.SlotFill,
            layout.CloseButton.Contains(mouseCanvas) ? CarbonUiPalette.DangerBorder : CarbonUiPalette.BorderSubtle);

        // Map viewport & explored chunks
        skin.DrawInset(spriteBatch, in layout.MapViewport, s_fogBackground, CarbonUiPalette.BorderSubtle);
        WorldMapView view = CreateView(state, in layout.MapViewport);
        _atlasCache.DrawExploredTerrain(spriteBatch, archive, world.ChunkWorld, in view);
        skin.DrawInset(spriteBatch, in layout.MapStatusStrip, s_statusStripBg, CarbonUiPalette.BorderSubtle);

        WorldMapSidebarRenderer.DrawSkin(spriteBatch, skin, archive, state, in layout, mouseCanvas);

        spriteBatch.End();
    }

    /// <summary>Pass 2: chunk grid, discovered POIs, live entities, pins, player arrow, toolbar glyphs, and caret.</summary>
    public void DrawGeometry(
        GeometryBatch batch,
        IWorldReadModel world,
        ExploredMapArchive archive,
        WorldMapUiState state,
        int viewportWidth,
        int viewportHeight,
        float animTime)
    {
        WorldMapLayout layout = WorldMapLayout.Compute(viewportWidth, viewportHeight);
        WorldMapView view = CreateView(state, in layout.MapViewport);
        float tileSize = MathF.Max(1f, world.ChunkWorld.TileSize);

        // Toolbar pin glyphs & close X
        for (int i = 0; i < WorldMapLayout.PinIconCount; i++)
        {
            RectangleF rect = layout.GetPinToolButton(i);
            MapPinGlyphs.DrawPin(batch, rect.Center, (MapPinIcon)i, 6.5f);
        }

        DrawCloseCross(batch, in layout.CloseButton);

        // Chunk grid inside MapViewport
        (int minCx, int minCy, int maxCx, int maxCy) = view.VisibleChunks();
        if (view.PixelsPerTile >= 1.2f)
        {
            for (int cx = minCx; cx <= maxCx + 1; cx++)
            {
                float sx = view.Project(cx * Chunk2D.Size, 0f).X;
                if (sx >= layout.MapViewport.X && sx <= layout.MapViewport.Right)
                {
                    batch.DrawLine(new Vector2(sx, layout.MapViewport.Y), new Vector2(sx, layout.MapViewport.Bottom - 26f), s_chunkGridColor, 1f);
                }
            }

            for (int cy = minCy; cy <= maxCy + 1; cy++)
            {
                float sy = view.Project(0f, cy * Chunk2D.Size).Y;
                if (sy >= layout.MapViewport.Y && sy <= layout.MapViewport.Bottom - 26f)
                {
                    batch.DrawLine(new Vector2(layout.MapViewport.X, sy), new Vector2(layout.MapViewport.Right, sy), s_chunkGridColor, 1f);
                }
            }
        }

        // Permanent discovered POIs
        if (state.ShowLandmarks)
        {
            IReadOnlyList<MapPoiRecord> pois = archive.DiscoveredPois;
            for (int i = 0; i < pois.Count; i++)
            {
                MapPoiRecord poi = pois[i];
                Vector2 p = view.Project(poi.TileX + 0.5f, poi.TileY + 0.5f);
                if (!IsInMapPlot(in layout, p, 8f))
                {
                    continue;
                }

                if (poi.Type == PointOfInterestType.MountainShrine)
                {
                    MapPinGlyphs.DrawShrineMarker(batch, p, 6f);
                }
                else
                {
                    batch.FillCircle(p, 6f, s_playerArrowOutline, 12);
                    batch.FillCircle(p, 4.5f, s_village, 12);
                }
            }
        }

        // Live AoI entities
        IReadOnlyList<RemoteEntityView> remotes = world.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView r = remotes[i];
            if (r.Kind is Contracts.Entities.EntityKind.LootDrop or Contracts.Entities.EntityKind.Projectile)
            {
                continue;
            }

            MinimapIconKind kind = MinimapIconCollector.Classify(in r, world);
            bool isLandmarkNpc = kind is MinimapIconKind.Trader or MinimapIconKind.Blacksmith or MinimapIconKind.Npc;
            if (isLandmarkNpc && !state.ShowLandmarks)
            {
                continue;
            }

            if (!isLandmarkNpc && !state.ShowMonsters)
            {
                continue;
            }

            Vector2 p = view.ProjectWorld(r.Position, tileSize);
            if (!IsInMapPlot(in layout, p, 6f))
            {
                continue;
            }

            MapPinGlyphs.DrawActorMarker(batch, kind, p, scale: 1.32f);
        }

        // Death marker & Player pins
        if (state.ShowPins)
        {
            if (archive.LastDeathTile is (float dtx, float dty))
            {
                Vector2 dp = view.Project(dtx, dty);
                if (IsInMapPlot(in layout, dp, 8f))
                {
                    if (archive.IsTrackingDeath)
                    {
                        batch.DrawCircle(dp, 9f, new ColorRgba(248, 82, 82, 220), 14, 1.4f);
                    }

                    MapPinGlyphs.DrawDeathMarker(batch, dp, 5.5f);
                }
            }

            ReadOnlyCollection<MapPinEntry> pins = archive.Pins;
            for (int i = 0; i < pins.Count; i++)
            {
                MapPinEntry pin = pins[i];
                Vector2 pp = view.Project(pin.TileX, pin.TileY);
                if (!IsInMapPlot(in layout, pp, 8f))
                {
                    continue;
                }

                bool isRoute = pin.Id == archive.ActivePinId;
                bool isSel = pin.Id == state.SelectedPinId;
                MapPinGlyphs.DrawPin(batch, pp, pin.Icon, 7.2f, isRoute, isSel);
            }
        }

        // Player arrow
        Vector2 playerScreen = view.ProjectWorld(world.LocalPlayerInterpolatedPosition, tileSize);
        if (IsInMapPlot(in layout, playerScreen, 6f))
        {
            (Vector2 tip, Vector2 left, Vector2 right) = MinimapRadarWidget.GetArrow(playerScreen, world.LocalFacingDirection);
            batch.FillTriangle(
                playerScreen + ((tip - playerScreen) * 1.35f),
                playerScreen + ((left - playerScreen) * 1.35f),
                playerScreen + ((right - playerScreen) * 1.35f),
                s_playerArrowOutline);
            batch.FillTriangle(tip, left, right, s_playerArrowFill);
        }

        // Ghost preview when a pin icon is armed and hovering over map
        if (state.ArmedPinIcon is MapPinIcon armed && IsInMapPlot(in layout, _lastMouseCanvas, 6f))
        {
            batch.DrawCircle(_lastMouseCanvas, 11f, MapPinGlyphs.GetPinColor(armed) with { A = 190 }, 16, 1.3f);
            MapPinGlyphs.DrawPin(batch, _lastMouseCanvas, armed, 6.5f);
        }

        batch.DrawRectangle(in layout.MapViewport, CarbonUiPalette.BorderOuter, 1.2f);

        WorldMapSidebarRenderer.DrawGeometry(batch, archive, state, in layout, animTime);
    }

    /// <summary>Pass 3: modal title, pin names, biome/coordinate cursor readout, inspector editor, and list rows.</summary>
    public void DrawText(
        SpriteBatch spriteBatch,
        GameFontSet fonts,
        ExploredMapArchive archive,
        WorldMapUiState state,
        IVectorArtStore? art,
        int viewportWidth,
        int viewportHeight)
    {
        BitmapFont font = fonts.Ui;
        BitmapFont displayFont = fonts.Display;
        BitmapFont numericFont = fonts.Numeric;
        WorldMapLayout layout = WorldMapLayout.Compute(viewportWidth, viewportHeight);
        WorldMapView view = CreateView(state, in layout.MapViewport);
        ColorRgba outline = CarbonUiPalette.TextOutline;

        spriteBatch.DrawOutlinedString(displayFont, GameText.Get("world_map.title"), new Vector2(layout.TitleRect.X, layout.TitleRect.Y + 2f), CarbonUiPalette.TextWarm, outline, 1, 1.05f);

        string exploredText = GameText.Format("world_map.explored_count", new TextArg("count", archive.ExploredChunkCount));
        spriteBatch.DrawOutlinedString(numericFont, exploredText, new Vector2(layout.StatsRect.X, layout.StatsRect.Y + 2f), CarbonUiPalette.TextMuted, outline, 1, 0.85f);

        CarbonUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("world_map.tool_browse"), in layout.BrowseModeButton,
            state.ArmedPinIcon is null ? CarbonUiPalette.TextWarm : CarbonUiPalette.TextPrimary, outline, 0.8f);
        CarbonUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("world_map.center"), in layout.CenterButton, CarbonUiPalette.TextPrimary, outline, 0.8f);
        CarbonUiSkin.DrawCenteredText(spriteBatch, font, "-", in layout.ZoomOutButton, CarbonUiPalette.TextPrimary, outline, 1.0f);
        CarbonUiSkin.DrawCenteredText(spriteBatch, font, "+", in layout.ZoomInButton, CarbonUiPalette.TextPrimary, outline, 1.0f);

        CarbonUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("world_map.filter_monsters"), in layout.FilterMonstersButton,
            state.ShowMonsters ? CarbonUiPalette.TextWarm : CarbonUiPalette.TextMuted, outline, 0.75f);
        CarbonUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("world_map.filter_landmarks"), in layout.FilterLandmarksButton,
            state.ShowLandmarks ? CarbonUiPalette.TextWarm : CarbonUiPalette.TextMuted, outline, 0.75f);
        CarbonUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("world_map.filter_pins"), in layout.FilterPinsButton,
            state.ShowPins ? CarbonUiPalette.TextWarm : CarbonUiPalette.TextMuted, outline, 0.75f);

        // Pin labels drawn over map when zoomed moderately in or selected/active
        if (state.ShowPins)
        {
            ReadOnlyCollection<MapPinEntry> pins = archive.Pins;
            for (int i = 0; i < pins.Count; i++)
            {
                MapPinEntry pin = pins[i];
                if (view.PixelsPerTile < 1.2f && pin.Id != state.SelectedPinId && pin.Id != archive.ActivePinId)
                {
                    continue;
                }

                Vector2 pp = view.Project(pin.TileX, pin.TileY);
                if (!IsInMapPlot(in layout, pp, 10f))
                {
                    continue;
                }

                RectangleF labelBox = new(pp.X - 60f, pp.Y + 9f, 120f, 14f);
                CarbonUiSkin.DrawCenteredText(spriteBatch, font, pin.Name, in labelBox, CarbonUiPalette.TextPrimary, outline, 0.72f);
            }
        }

        // Map bottom cursor readout (land/biome name in Display/Cinzel when over explored terrain)
        string cursorInfo = string.Empty;
        BitmapFont cursorFont = font;
        if (IsInMapPlot(in layout, _lastMouseCanvas, 2f))
        {
            (float tx, float ty) = view.ScreenToTile(_lastMouseCanvas);
            int itx = (int)MathF.Floor(tx);
            int ity = (int)MathF.Floor(ty);
            bool exploredBiome = archive.TryGetExploredBiome(itx, ity, out BiomeType biome);
            string biomeText = exploredBiome
                ? (art?.GetBiomeDisplayName((byte)biome) ?? biome.ToString())
                : GameText.Get("world_map.unexplored");
            cursorInfo = GameText.Format(
                "world_map.cursor_readout",
                new TextArg("x", itx),
                new TextArg("y", ity),
                new TextArg("biome", biomeText));
            if (exploredBiome)
            {
                cursorFont = displayFont;
            }
        }
        if (cursorInfo.Length > 0)
        {
            spriteBatch.DrawOutlinedString(cursorFont, cursorInfo, new Vector2(layout.MapStatusStrip.X + 8f, layout.MapStatusStrip.Y + 4f), CarbonUiPalette.TextMuted, outline, 1, 0.78f);
        }

        WorldMapSidebarRenderer.DrawText(spriteBatch, font, numericFont, archive, state, in layout);
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _atlasCache.Dispose();
            _disposed = true;
        }
    }

    /// <summary>Commits the active draft name to <paramref name="archive"/> or reverts to <see cref="WorldMapUiState.PreEditPinName"/> when cleared empty.</summary>
    public static void CommitOrRevertDraftName(WorldMapUiState state, ExploredMapArchive archive) =>
        WorldMapInputController.CommitOrRevertDraftName(state, archive);

    internal static (int Start, int VisibleCount, int DeathOffset) GetVisiblePinWindow(
        ExploredMapArchive archive,
        WorldMapUiState state,
        in WorldMapLayout layout) =>
        WorldMapSidebarRenderer.GetVisiblePinWindow(archive, state, in layout);

    private static WorldMapView CreateView(WorldMapUiState state, in RectangleF viewport) =>
        new(state.CenterTileX, state.CenterTileY, state.RadiusTiles, viewport);

    internal static bool IsInMapPlot(in WorldMapLayout layout, Vector2 p, float margin) =>
        p.X >= layout.MapViewport.X + margin && p.X <= layout.MapViewport.Right - margin &&
        p.Y >= layout.MapViewport.Y + margin && p.Y <= layout.MapViewport.Bottom - 26f - margin;

    private static void DrawToolbarButtonSkin(SpriteBatch spriteBatch, CarbonUiSkin skin, in RectangleF rect, Vector2 mouseCanvas, bool active) =>
        skin.DrawButton(spriteBatch, in rect,
            active ? CarbonUiPalette.SlotSelectedFill : (rect.Contains(mouseCanvas) ? CarbonUiPalette.SlotHoverFill : CarbonUiPalette.SlotFill),
            active ? CarbonUiPalette.BorderActive : CarbonUiPalette.BorderSubtle);

    internal static void DrawCloseCross(GeometryBatch batch, in RectangleF rect, float half = 5f)
    {
        Vector2 c = rect.Center;
        batch.DrawLine(new Vector2(c.X - half, c.Y - half), new Vector2(c.X + half, c.Y + half), CarbonUiPalette.TextPrimary, 1.5f);
        batch.DrawLine(new Vector2(c.X + half, c.Y - half), new Vector2(c.X - half, c.Y + half), CarbonUiPalette.TextPrimary, 1.5f);
    }
}
