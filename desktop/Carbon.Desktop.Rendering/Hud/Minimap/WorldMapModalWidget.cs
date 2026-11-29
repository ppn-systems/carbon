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
using Carbon.Graphics.Fonts.Layout;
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
    private const float PanThresholdSq = 25f;

    private static readonly ColorRgba s_backdropScrim = new(4, 6, 12, 165);
    private static readonly ColorRgba s_fogBackground = new(10, 14, 22, 255);
    private static readonly ColorRgba s_chunkGridColor = new(38, 48, 66, 95);
    private static readonly ColorRgba s_statusStripBg = new(10, 13, 20, 212);
    private static readonly ColorRgba s_playerArrowOutline = new(12, 16, 24, 255);
    private static readonly ColorRgba s_playerArrowFill = new(255, 255, 255, 255);
    private static readonly ColorRgba s_otherPlayer = new(56, 189, 248, 255);
    private static readonly ColorRgba s_monster = new(239, 68, 68, 255);
    private static readonly ColorRgba s_npc = new(250, 204, 21, 255);
    private static readonly ColorRgba s_village = new(234, 179, 8, 255);

    private readonly WorldMapAtlasCache _atlasCache;
    private Vector2 _panAnchorMouse;
    private float _panAnchorTileX;
    private float _panAnchorTileY;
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
        int viewportHeight)
    {
        if (delta == 0)
        {
            return false;
        }

        WorldMapLayout layout = WorldMapLayout.Compute(viewportWidth, viewportHeight);
        if (layout.MapViewport.Contains(mousePos) && !layout.MapStatusStrip.Contains(mousePos))
        {
            WorldMapView before = CreateView(state, in layout.MapViewport);
            (float anchorX, float anchorY) = before.ScreenToTile(mousePos);
            state.AdjustZoom(delta);
            WorldMapView after = CreateView(state, in layout.MapViewport);
            (float shiftedX, float shiftedY) = after.ScreenToTile(mousePos);
            state.CenterTileX += anchorX - shiftedX;
            state.CenterTileY += anchorY - shiftedY;
            return true;
        }

        if (layout.PinListArea.Contains(mousePos))
        {
            int totalRows = archive.Pins.Count + (archive.LastDeathTile.HasValue ? 1 : 0);
            int maxOffset = Math.Max(0, totalRows - layout.VisiblePinRows);
            state.PinListScrollOffset = Math.Clamp(state.PinListScrollOffset - delta, 0, maxOffset);
            return true;
        }

        return false;
    }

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
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(archive);
        ArgumentNullException.ThrowIfNull(world);

        _lastMouseCanvas = mouseCanvas;
        WorldMapLayout layout = WorldMapLayout.Compute(viewportWidth, viewportHeight);
        float tileSize = MathF.Max(1f, world.ChunkWorld.TileSize);
        Vector2 playerTile = world.LocalPlayerInterpolatedPosition / tileSize;

        if (!state.HasInitializedView)
        {
            state.CenterOnTile(playerTile.X, playerTile.Y);
        }

        // Handle active pan drag strictly on the map plot area (excluding status bar).
        bool inMapPlot = IsInMapPlot(in layout, mouseCanvas, 0f);
        if (leftClickPressed && inMapPlot)
        {
            state.IsPanning = true;
            state.DragMovedBeyondThreshold = false;
            _panAnchorMouse = mouseCanvas;
            _panAnchorTileX = state.CenterTileX;
            _panAnchorTileY = state.CenterTileY;
        }

        if (state.IsPanning)
        {
            if (leftMouseDown)
            {
                Vector2 diff = mouseCanvas - _panAnchorMouse;
                if (!state.DragMovedBeyondThreshold && diff.LengthSquared() > PanThresholdSq)
                {
                    state.DragMovedBeyondThreshold = true;
                }

                if (state.DragMovedBeyondThreshold)
                {
                    WorldMapView view = CreateView(state, in layout.MapViewport);
                    float ppt = MathF.Max(0.001f, view.PixelsPerTile);
                    state.CenterTileX = _panAnchorTileX - (diff.X / ppt);
                    state.CenterTileY = _panAnchorTileY - (diff.Y / ppt);
                }
            }
            else
            {
                // Released inside map without dragging: treat as a map click (place armed pin or select existing pin).
                if (!state.DragMovedBeyondThreshold && inMapPlot)
                {
                    this.HandleMapCanvasClick(mouseCanvas, state, archive, in layout);
                }

                state.IsPanning = false;
                state.DragMovedBeyondThreshold = false;
            }
        }

        if (rightClickPressed && inMapPlot)
        {
            WorldMapView view = CreateView(state, in layout.MapViewport);
            if (TryFindPinNear(mouseCanvas, archive, in view, out MapPinEntry? hitPin) && hitPin is not null)
            {
                CommitOrRevertDraftName(state, archive);
                state.SelectPin(hitPin, focusNameEditor: false);
                archive.SetActivePin(archive.ActivePinId == hitPin.Id ? 0 : hitPin.Id);
            }
            else if (state.ArmedPinIcon is not null)
            {
                // Right-click while an icon tool is armed returns to pointer mode cleanly.
                state.ArmedPinIcon = null;
            }
        }

        if (!leftClickPressed)
        {
            return true;
        }

        if (layout.CloseButton.Contains(mouseCanvas) || !layout.Window.Contains(mouseCanvas))
        {
            CommitOrRevertDraftName(state, archive);
            state.OnClosed();
            return false;
        }

        // Blur/commit pin name editing immediately whenever the user clicks outside the name input box.
        if (state.IsEditingPinName && !layout.NameInputBox.Contains(mouseCanvas))
        {
            CommitOrRevertDraftName(state, archive);
            state.IsEditingPinName = false;
        }

        // Toolbar buttons
        if (layout.BrowseModeButton.Contains(mouseCanvas))
        {
            state.ArmedPinIcon = null;
            state.IsEditingPinName = false;
            return true;
        }

        for (int i = 0; i < WorldMapLayout.PinIconCount; i++)
        {
            if (layout.GetPinToolButton(i).Contains(mouseCanvas))
            {
                MapPinIcon chosen = (MapPinIcon)i;
                state.ArmedPinIcon = state.ArmedPinIcon == chosen ? null : chosen;
                state.IsEditingPinName = false;
                return true;
            }
        }

        if (layout.CenterButton.Contains(mouseCanvas))
        {
            state.CenterOnTile(playerTile.X, playerTile.Y);
            return true;
        }

        if (layout.ZoomInButton.Contains(mouseCanvas))
        {
            state.AdjustZoom(1);
            return true;
        }

        if (layout.ZoomOutButton.Contains(mouseCanvas))
        {
            state.AdjustZoom(-1);
            return true;
        }

        if (layout.FilterMonstersButton.Contains(mouseCanvas))
        {
            state.ShowMonsters = !state.ShowMonsters;
            return true;
        }

        if (layout.FilterLandmarksButton.Contains(mouseCanvas))
        {
            state.ShowLandmarks = !state.ShowLandmarks;
            return true;
        }

        if (layout.FilterPinsButton.Contains(mouseCanvas))
        {
            state.ShowPins = !state.ShowPins;
            return true;
        }

        // Inspector clicks
        if (layout.NameInputBox.Contains(mouseCanvas) && state.SelectedPinId != 0 && archive.FindPin(state.SelectedPinId) is { } selectedForName)
        {
            state.SelectPin(selectedForName, focusNameEditor: true);
            return true;
        }

        if (state.SelectedPinId != 0 && archive.FindPin(state.SelectedPinId) is { } selectedPin)
        {
            for (int i = 0; i < WorldMapLayout.PinIconCount; i++)
            {
                if (layout.GetInspectorIconButton(i).Contains(mouseCanvas))
                {
                    _ = archive.SetPinIcon(selectedPin.Id, (MapPinIcon)i);
                    return true;
                }
            }

            if (layout.TrackButton.Contains(mouseCanvas))
            {
                archive.SetActivePin(archive.ActivePinId == selectedPin.Id ? 0 : selectedPin.Id);
                return true;
            }

            if (layout.DeleteButton.Contains(mouseCanvas))
            {
                _ = archive.RemovePin(selectedPin.Id);
                state.SelectPin(null);
                return true;
            }
        }
        else if (state.SelectedDeathMarker && archive.LastDeathTile.HasValue)
        {
            if (layout.TrackButton.Contains(mouseCanvas))
            {
                archive.SetTrackDeathMarker(!archive.IsTrackingDeath);
                return true;
            }

            if (layout.DeleteButton.Contains(mouseCanvas))
            {
                archive.ClearDeathMarker();
                state.SelectedDeathMarker = false;
                return true;
            }
        }

        // Sidebar pin list rows (with optional Death row first)
        return this.HandlePinListClicks(mouseCanvas, state, archive, in layout);
    }

    /// <summary>Commits edited draft name back to the active pin when typing.</summary>
    public static void SyncDraftNameLive(WorldMapUiState state, ExploredMapArchive archive)
    {
        if (state.SelectedPinId != 0 && !string.IsNullOrWhiteSpace(state.PinNameDraft))
        {
            _ = archive.RenamePin(state.SelectedPinId, state.PinNameDraft);
        }
    }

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

        // Sidebar Inspector
        skin.DrawCard(spriteBatch, in layout.InspectorCard, CarbonUiPalette.BorderSubtle);
        MapPinEntry? selectedPin = state.SelectedPinId != 0 ? archive.FindPin(state.SelectedPinId) : null;
        if (selectedPin is not null)
        {
            skin.DrawInset(spriteBatch, in layout.NameInputBox, CarbonUiPalette.SlotFill,
                state.IsEditingPinName ? CarbonUiPalette.BorderActive : CarbonUiPalette.BorderSubtle);
            for (int i = 0; i < WorldMapLayout.PinIconCount; i++)
            {
                RectangleF ir = layout.GetInspectorIconButton(i);
                bool active = selectedPin.Icon == (MapPinIcon)i;
                skin.DrawSlot(spriteBatch, in ir,
                    active ? CarbonUiPalette.SlotSelectedFill : CarbonUiPalette.SlotFill,
                    active ? MapPinGlyphs.GetPinColor((MapPinIcon)i) : CarbonUiPalette.BorderSubtle);
            }

            bool isTracked = archive.ActivePinId == selectedPin.Id;
            skin.DrawButton(spriteBatch, in layout.TrackButton,
                isTracked ? CarbonUiPalette.SlotSelectedFill : CarbonUiPalette.ConfirmFill,
                isTracked ? CarbonUiPalette.BorderActive : CarbonUiPalette.ConfirmBorder);
            skin.DrawButton(spriteBatch, in layout.DeleteButton, CarbonUiPalette.DangerFill, CarbonUiPalette.DangerBorder);
        }
        else if (state.SelectedDeathMarker && archive.LastDeathTile.HasValue)
        {
            skin.DrawButton(spriteBatch, in layout.TrackButton,
                archive.IsTrackingDeath ? CarbonUiPalette.SlotSelectedFill : CarbonUiPalette.ConfirmFill,
                archive.IsTrackingDeath ? CarbonUiPalette.BorderActive : CarbonUiPalette.ConfirmBorder);
            skin.DrawButton(spriteBatch, in layout.DeleteButton, CarbonUiPalette.DangerFill, CarbonUiPalette.DangerBorder);
        }

        // Sidebar Pin list
        skin.DrawCard(spriteBatch, in layout.PinListCard, CarbonUiPalette.BorderSubtle);
        (int start, int visCount, int deathOffset) = GetVisiblePinWindow(archive, state, in layout);
        for (int vis = 0; vis < visCount; vis++)
        {
            int itemIdx = start + vis;
            RectangleF rowRect = layout.GetPinRowRect(vis);
            RectangleF delRect = layout.GetPinRowDeleteRect(vis);
            bool isDeath = deathOffset == 1 && itemIdx == 0;
            bool isSelectedRow = isDeath ? state.SelectedDeathMarker : (!state.SelectedDeathMarker && selectedPin is not null && archive.Pins[itemIdx - deathOffset].Id == selectedPin.Id);
            skin.DrawSlot(spriteBatch, in rowRect,
                isSelectedRow ? CarbonUiPalette.SlotSelectedFill : (rowRect.Contains(mouseCanvas) ? CarbonUiPalette.SlotHoverFill : CarbonUiPalette.SlotFill),
                isSelectedRow ? CarbonUiPalette.BorderActive : CarbonUiPalette.BorderSubtle);
            skin.DrawButton(spriteBatch, in delRect,
                delRect.Contains(mouseCanvas) ? CarbonUiPalette.DangerFill : CarbonUiPalette.CardFill,
                CarbonUiPalette.DangerBorder);
        }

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

        // Inspector icon glyphs + text caret
        MapPinEntry? selectedPin = state.SelectedPinId != 0 ? archive.FindPin(state.SelectedPinId) : null;
        if (selectedPin is not null)
        {
            for (int i = 0; i < WorldMapLayout.PinIconCount; i++)
            {
                MapPinGlyphs.DrawPin(batch, layout.GetInspectorIconButton(i).Center, (MapPinIcon)i, 6f);
            }

            if (state.IsEditingPinName && ((int)(animTime * 2f) & 1) == 0)
            {
                float caretX = layout.NameInputBox.X + 8f + (state.PinNameDraftLength * 7.2f);
                caretX = MathF.Min(caretX, layout.NameInputBox.Right - 8f);
                batch.DrawLine(new Vector2(caretX, layout.NameInputBox.Y + 6f), new Vector2(caretX, layout.NameInputBox.Bottom - 6f), CarbonUiPalette.TextWarm, 1.5f);
            }
        }

        // Sidebar pin rows glyphs
        (int start, int visCount, int deathOffset) = GetVisiblePinWindow(archive, state, in layout);
        for (int vis = 0; vis < visCount; vis++)
        {
            int itemIdx = start + vis;
            RectangleF rowRect = layout.GetPinRowRect(vis);
            RectangleF delRect = layout.GetPinRowDeleteRect(vis);
            Vector2 iconPos = new(rowRect.X + 15f, rowRect.Y + (rowRect.Height * 0.5f));
            if (deathOffset == 1 && itemIdx == 0)
            {
                MapPinGlyphs.DrawDeathMarker(batch, iconPos, 4.5f);
            }
            else
            {
                MapPinEntry pin = archive.Pins[itemIdx - deathOffset];
                MapPinGlyphs.DrawPin(batch, iconPos, pin.Icon, 5.2f, isActiveRoute: pin.Id == archive.ActivePinId);
            }

            DrawCloseCross(batch, in delRect, 4.2f);
        }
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
        string cursorInfo;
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
        else if (state.ArmedPinIcon is not null)
        {
            cursorInfo = GameText.Get("world_map.hint_place_armed");
        }
        else
        {
            cursorInfo = GameText.Get("world_map.hint_default");
        }

        spriteBatch.DrawOutlinedString(cursorFont, cursorInfo, new Vector2(layout.MapStatusStrip.X + 8f, layout.MapStatusStrip.Y + 4f), CarbonUiPalette.TextMuted, outline, 1, 0.78f);

        // Sidebar Inspector text
        spriteBatch.DrawOutlinedString(font, GameText.Get("world_map.inspector_title"), new Vector2(layout.InspectorCard.X + 10f, layout.InspectorCard.Y + 8f), CarbonUiPalette.TextWarm, outline, 1, 0.9f);
        MapPinEntry? selectedPin = state.SelectedPinId != 0 ? archive.FindPin(state.SelectedPinId) : null;
        if (selectedPin is not null)
        {
            Span<char> coordBuf = stackalloc char[32];
            ReadOnlySpan<char> coordSpan = FormatParenCoords((int)MathF.Floor(selectedPin.TileX), (int)MathF.Floor(selectedPin.TileY), coordBuf);
            spriteBatch.DrawOutlinedString(numericFont, coordSpan, new Vector2(layout.InspectorCard.X + 10f, layout.InspectorCard.Y + 26f), CarbonUiPalette.TextMuted, outline, 1, 0.78f);

            bool showPlaceholder = state.IsEditingPinName && state.PinNameDraftLength == 0;
            string shownText = state.IsEditingPinName
                ? (showPlaceholder ? GameText.Get("world_map.name_placeholder") : state.PinNameDraft)
                : selectedPin.Name;
            ColorRgba nameColor = showPlaceholder ? CarbonUiPalette.TextMuted : CarbonUiPalette.TextPrimary;
            string clipped = CarbonUiSkin.TruncateToWidth(font, shownText, layout.NameInputBox.Width - 16f, 0.85f);
            spriteBatch.DrawOutlinedString(font, clipped, new Vector2(layout.NameInputBox.X + 8f, layout.NameInputBox.Y + 7f), nameColor, outline, 1, 0.85f);

            bool isTracked = archive.ActivePinId == selectedPin.Id;
            CarbonUiSkin.DrawCenteredText(spriteBatch, font,
                GameText.Get(isTracked ? "world_map.stop_route" : "world_map.start_route"),
                in layout.TrackButton, CarbonUiPalette.TextPrimary, outline, 0.8f);
            CarbonUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("world_map.delete_pin"), in layout.DeleteButton, CarbonUiPalette.TextPrimary, outline, 0.8f);
        }
        else if (state.SelectedDeathMarker && archive.LastDeathTile is (float dtx, float dty))
        {
            string deathTitle = GameText.Get("world_map.death_marker");
            Span<char> deathBuf = stackalloc char[32];
            ReadOnlySpan<char> deathCoord = FormatParenCoords((int)MathF.Floor(dtx), (int)MathF.Floor(dty), deathBuf);
            spriteBatch.DrawOutlinedString(font, deathTitle, new Vector2(layout.InspectorCard.X + 10f, layout.InspectorCard.Y + 34f), CarbonUiPalette.TextPrimary, outline, 1, 0.85f);
            spriteBatch.DrawOutlinedString(numericFont, deathCoord, new Vector2(layout.InspectorCard.X + 10f, layout.InspectorCard.Y + 54f), CarbonUiPalette.TextMuted, outline, 1, 0.8f);

            CarbonUiSkin.DrawCenteredText(spriteBatch, font,
                GameText.Get(archive.IsTrackingDeath ? "world_map.stop_route" : "world_map.start_route"),
                in layout.TrackButton, CarbonUiPalette.TextPrimary, outline, 0.8f);
            CarbonUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("world_map.delete_pin"), in layout.DeleteButton, CarbonUiPalette.TextPrimary, outline, 0.8f);
        }
        else
        {
            string emptyHint = GameText.Get(state.ArmedPinIcon is not null ? "world_map.hint_place_armed" : "world_map.inspector_empty");
            TextLayoutOptions wrap = new(layout.InspectorCard.Width - 20f, wordWrap: true);
            spriteBatch.DrawOutlinedString(font, emptyHint, new Vector2(layout.InspectorCard.X + 10f, layout.InspectorCard.Y + 38f), in wrap, CarbonUiPalette.TextMuted, outline, 1, 0.78f);
        }

        // Sidebar Pin List text
        string listHeader = GameText.Format(
            "world_map.pin_list_header",
            new TextArg("count", archive.Pins.Count),
            new TextArg("max", ExploredMapArchive.MaxPins));
        spriteBatch.DrawOutlinedString(font, listHeader, new Vector2(layout.PinListCard.X + 10f, layout.PinListCard.Y + 6f), CarbonUiPalette.TextWarm, outline, 1, 0.86f);

        (int start, int visCount, int deathOffset) = GetVisiblePinWindow(archive, state, in layout);
        for (int vis = 0; vis < visCount; vis++)
        {
            int itemIdx = start + vis;
            RectangleF rowRect = layout.GetPinRowRect(vis);
            string rowText;
            ColorRgba rowColor = CarbonUiPalette.TextPrimary;
            if (deathOffset == 1 && itemIdx == 0)
            {
                rowText = GameText.Get("world_map.death_marker");
                if (archive.IsTrackingDeath)
                {
                    rowColor = CarbonUiPalette.TextWarm;
                }
            }
            else
            {
                MapPinEntry pin = archive.Pins[itemIdx - deathOffset];
                rowText = pin.Name;
                if (pin.Id == archive.ActivePinId)
                {
                    rowColor = CarbonUiPalette.TextWarm;
                }
            }

            string clipped = CarbonUiSkin.TruncateToWidth(font, rowText, rowRect.Width - 62f, 0.8f);
            spriteBatch.DrawOutlinedString(font, clipped, new Vector2(rowRect.X + 28f, rowRect.Y + 9f), rowColor, outline, 1, 0.8f);
        }
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _atlasCache.Dispose();
            _disposed = true;
        }
    }

    private void HandleMapCanvasClick(Vector2 mouseCanvas, WorldMapUiState state, ExploredMapArchive archive, in WorldMapLayout layout)
    {
        WorldMapView view = CreateView(state, in layout.MapViewport);
        if (state.ArmedPinIcon is MapPinIcon armedIcon)
        {
            (float tileX, float tileY) = view.ScreenToTile(mouseCanvas);
            if (archive.AddPin(tileX, tileY, armedIcon, name: null, activateNavigation: true) is { } created)
            {
                state.SelectPin(created, focusNameEditor: true, startBlankDraft: true);
            }

            return;
        }

        if (TryFindPinNear(mouseCanvas, archive, in view, out MapPinEntry? hitPin) && hitPin is not null)
        {
            state.SelectPin(hitPin, focusNameEditor: false);
            return;
        }

        if (archive.LastDeathTile is (float dx, float dy))
        {
            Vector2 dp = view.Project(dx, dy);
            if (Vector2.DistanceSquared(dp, mouseCanvas) <= 16f * 16f)
            {
                state.SelectPin(null);
                state.SelectedDeathMarker = true;
                return;
            }
        }

        state.IsEditingPinName = false;
    }

    private bool HandlePinListClicks(Vector2 mouseCanvas, WorldMapUiState state, ExploredMapArchive archive, in WorldMapLayout layout)
    {
        (int start, int visCount, int deathOffset) = GetVisiblePinWindow(archive, state, in layout);
        for (int vis = 0; vis < visCount; vis++)
        {
            int itemIdx = start + vis;
            RectangleF rowRect = layout.GetPinRowRect(vis);
            if (!rowRect.Contains(mouseCanvas))
            {
                continue;
            }

            RectangleF delRect = layout.GetPinRowDeleteRect(vis);
            bool isDeath = deathOffset == 1 && itemIdx == 0;
            if (isDeath)
            {
                if (delRect.Contains(mouseCanvas))
                {
                    archive.ClearDeathMarker();
                    state.SelectedDeathMarker = false;
                }
                else
                {
                    state.SelectPin(null);
                    state.SelectedDeathMarker = true;
                    if (archive.LastDeathTile is (float dx, float dy))
                    {
                        state.CenterOnTile(dx, dy);
                    }
                }

                return true;
            }

            MapPinEntry pin = archive.Pins[itemIdx - deathOffset];
            if (delRect.Contains(mouseCanvas))
            {
                bool wasSelected = state.SelectedPinId == pin.Id;
                _ = archive.RemovePin(pin.Id);
                if (wasSelected)
                {
                    state.SelectPin(null);
                }
            }
            else
            {
                state.SelectPin(pin, focusNameEditor: false);
                state.CenterOnTile(pin.TileX, pin.TileY);
            }

            return true;
        }

        return true;
    }

    /// <summary>Commits the active draft name to <paramref name="archive"/> or reverts to <see cref="WorldMapUiState.PreEditPinName"/> when cleared empty.</summary>
    public static void CommitOrRevertDraftName(WorldMapUiState state, ExploredMapArchive archive)
    {
        if (state.SelectedPinId == 0)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(state.PinNameDraft))
        {
            _ = archive.RenamePin(state.SelectedPinId, state.PinNameDraft);
        }
        else if (!string.IsNullOrEmpty(state.PreEditPinName))
        {
            _ = archive.RenamePin(state.SelectedPinId, state.PreEditPinName);
        }
    }

    private static (int Start, int VisibleCount, int DeathOffset) GetVisiblePinWindow(
        ExploredMapArchive archive,
        WorldMapUiState state,
        in WorldMapLayout layout)
    {
        int deathOffset = archive.LastDeathTile.HasValue ? 1 : 0;
        int totalRows = archive.Pins.Count + deathOffset;
        int maxOffset = Math.Max(0, totalRows - layout.VisiblePinRows);
        int start = Math.Clamp(state.PinListScrollOffset, 0, maxOffset);
        state.PinListScrollOffset = start;
        int visCount = Math.Min(layout.VisiblePinRows, Math.Max(0, totalRows - start));
        return (start, visCount, deathOffset);
    }

    private static ReadOnlySpan<char> FormatParenCoords(int tileX, int tileY, Span<char> buffer)
    {
        if (buffer.Length < 8)
        {
            return [];
        }

        buffer[0] = '(';
        ReadOnlySpan<char> inner = MinimapRadarWidget.FormatCoordinates(tileX, tileY, buffer[1..]);
        if (inner.IsEmpty || 1 + inner.Length >= buffer.Length)
        {
            return [];
        }

        buffer[1 + inner.Length] = ')';
        return buffer[..(2 + inner.Length)];
    }

    private static bool TryFindPinNear(Vector2 mouseCanvas, ExploredMapArchive archive, in WorldMapView view, out MapPinEntry? match)
    {
        const float maxDistSq = 15f * 15f;
        float bestDist = maxDistSq;
        match = null;
        ReadOnlyCollection<MapPinEntry> pins = archive.Pins;
        for (int i = 0; i < pins.Count; i++)
        {
            Vector2 p = view.Project(pins[i].TileX, pins[i].TileY);
            float d = Vector2.DistanceSquared(p, mouseCanvas);
            if (d <= bestDist)
            {
                bestDist = d;
                match = pins[i];
            }
        }

        return match is not null;
    }

    private static WorldMapView CreateView(WorldMapUiState state, in RectangleF viewport) =>
        new(state.CenterTileX, state.CenterTileY, state.RadiusTiles, viewport);

    private static bool IsInMapPlot(in WorldMapLayout layout, Vector2 p, float margin) =>
        p.X >= layout.MapViewport.X + margin && p.X <= layout.MapViewport.Right - margin &&
        p.Y >= layout.MapViewport.Y + margin && p.Y <= layout.MapViewport.Bottom - 26f - margin;

    private static void DrawToolbarButtonSkin(SpriteBatch spriteBatch, CarbonUiSkin skin, in RectangleF rect, Vector2 mouseCanvas, bool active) =>
        skin.DrawButton(spriteBatch, in rect,
            active ? CarbonUiPalette.SlotSelectedFill : (rect.Contains(mouseCanvas) ? CarbonUiPalette.SlotHoverFill : CarbonUiPalette.SlotFill),
            active ? CarbonUiPalette.BorderActive : CarbonUiPalette.BorderSubtle);

    private static void DrawCloseCross(GeometryBatch batch, in RectangleF rect, float half = 5f)
    {
        Vector2 c = rect.Center;
        batch.DrawLine(new Vector2(c.X - half, c.Y - half), new Vector2(c.X + half, c.Y + half), CarbonUiPalette.TextPrimary, 1.5f);
        batch.DrawLine(new Vector2(c.X + half, c.Y - half), new Vector2(c.X - half, c.Y + half), CarbonUiPalette.TextPrimary, 1.5f);
    }
}
