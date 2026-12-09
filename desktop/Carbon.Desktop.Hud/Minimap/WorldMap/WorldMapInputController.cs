// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.ObjectModel;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Graphics.Batching.Common;
using Carbon.Desktop.Hud.Minimap.Pins;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>
/// Owns pan-drag gesture state and processes mouse, wheel, and pin-name editing input
/// for <see cref="WorldMapModalWidget"/>.
/// </summary>
internal sealed class WorldMapInputController
{
    private const float PanThresholdSq = 25f;

    private Vector2 _panAnchorMouse;
    private float _panAnchorTileX;
    private float _panAnchorTileY;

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

        WorldMapLayout layout = WorldMapLayout.Compute(viewportWidth, viewportHeight);
        float tileSize = MathF.Max(1f, world.ChunkWorld.TileSize);
        Vector2 playerTile = world.LocalPlayerInterpolatedPosition / tileSize;

        if (!state.HasInitializedView)
        {
            state.CenterOnTile(playerTile.X, playerTile.Y);
        }

        if (leftClickPressed && layout.LegendButton.Contains(mouseCanvas))
        {
            state.ShowLegend = !state.ShowLegend;
            return true;
        }

        bool inMapPlot = WorldMapModalWidget.IsInMapPlot(in layout, mouseCanvas, 0f);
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
                if (!state.DragMovedBeyondThreshold && inMapPlot)
                {
                    HandleMapCanvasClick(mouseCanvas, state, archive, in layout);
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

        if (state.IsEditingPinName && !layout.NameInputBox.Contains(mouseCanvas))
        {
            CommitOrRevertDraftName(state, archive);
            state.IsEditingPinName = false;
        }

        if (TryHandleToolbarClick(mouseCanvas, state, playerTile, in layout))
        {
            return true;
        }

        if (TryHandleInspectorClick(mouseCanvas, state, archive, in layout))
        {
            return true;
        }

        return HandlePinListClicks(mouseCanvas, state, archive, in layout);
    }

    public static void SyncDraftNameLive(WorldMapUiState state, ExploredMapArchive archive)
    {
        if (state.SelectedPinId != 0 && !string.IsNullOrWhiteSpace(state.PinNameDraft))
        {
            _ = archive.RenamePin(state.SelectedPinId, state.PinNameDraft);
        }
    }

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

    private static bool TryHandleToolbarClick(Vector2 mouseCanvas, WorldMapUiState state, Vector2 playerTile, in WorldMapLayout layout)
    {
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
                MapPinIconKind chosen = (MapPinIconKind)i;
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

        return false;
    }

    private static bool TryHandleInspectorClick(Vector2 mouseCanvas, WorldMapUiState state, ExploredMapArchive archive, in WorldMapLayout layout)
    {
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
                    _ = archive.SetPinIcon(selectedPin.Id, (MapPinIconKind)i);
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

        return false;
    }

    private static void HandleMapCanvasClick(Vector2 mouseCanvas, WorldMapUiState state, ExploredMapArchive archive, in WorldMapLayout layout)
    {
        WorldMapView view = CreateView(state, in layout.MapViewport);
        if (state.ArmedPinIcon is MapPinIconKind armedIcon)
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

    private static bool HandlePinListClicks(Vector2 mouseCanvas, WorldMapUiState state, ExploredMapArchive archive, in WorldMapLayout layout)
    {
        (int start, int visCount, int deathOffset) = WorldMapModalWidget.GetVisiblePinWindow(archive, state, in layout);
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

    private static WorldMapView CreateView(WorldMapUiState state, in Carbon.Graphics.Batching.Common.RectangleF viewport) =>
        new(state.CenterTileX, state.CenterTileY, state.RadiusTiles, viewport);
}
