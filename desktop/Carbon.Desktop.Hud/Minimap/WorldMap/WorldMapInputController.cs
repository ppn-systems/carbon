// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.ObjectModel;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Minimap.Markers;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Hud.Minimap.WorldMap.Marks;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>
/// The pointer and the wheel over the World Map: panning, zooming, the toolbar and the marks on the map.
/// </summary>
internal sealed class WorldMapInputController
{
    private const float PanThresholdSq = 25f;
    private const float SightMargin = 40f;

    private Vector2 _panAnchorMouse;
    private Vector2 _panAnchorTile;

    /// <summary>Scrolls the pin list under the cursor, or zooms the map about it; a positive notch turns toward the player.</summary>
    public static bool HandleWheel(int notches, Vector2 mouse, WorldMapUiState state, MapPins pins, WayMarker way, int viewportWidth, int viewportHeight, double now)
    {
        if (notches == 0)
        {
            return false;
        }

        WorldMapLayout layout = WorldMapLayout.Compute(viewportWidth, viewportHeight);
        WorldMapSidePanel panel = WorldMapSidePanel.For(in layout, pins, way, state);
        if (panel.Bounds.Contains(mouse))
        {
            _ = state.PinList.Step(notches);
            return true;
        }

        if (!WorldMapPlot.For(in layout, in panel, state).Contains(mouse, 0f))
        {
            return false;
        }

        state.Camera.Zoom(-notches, mouse, in layout, now);
        return true;
    }

    /// <summary>
    /// Takes the pointer over the toolbar, the map and the side panel. Returns <see langword="false"/> when the window
    /// asked to close (its cross or a click outside).
    /// </summary>
    public bool HandleInput(
        Vector2 mouseCanvas,
        bool leftClickPressed,
        bool leftMouseDown,
        bool rightClickPressed,
        WorldMapUiState state,
        MapPins pins,
        WayMarker way,
        IWorldTerrainView terrain,
        int viewportWidth,
        int viewportHeight,
        double now)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(pins);
        ArgumentNullException.ThrowIfNull(way);
        ArgumentNullException.ThrowIfNull(terrain);

        WorldMapLayout layout = WorldMapLayout.Compute(viewportWidth, viewportHeight);
        float tileSize = MathF.Max(1f, terrain.ChunkWorld.TileSize);
        Vector2 playerTile = terrain.LocalPlayerInterpolatedPosition / tileSize;

        if (!state.Camera.IsPlaced)
        {
            state.Camera.Place(playerTile);
        }

        if (leftClickPressed && layout.LegendButton.Contains(mouseCanvas))
        {
            state.ShowLegend = !state.ShowLegend;
            return true;
        }

        WorldMapSidePanel panel = WorldMapSidePanel.For(in layout, pins, way, state);
        RectangleF track = panel.ScrollTrack;
        if (state.PinScroll.HandlePointer(in track, panel.List.Range, mouseCanvas, leftClickPressed, leftMouseDown))
        {
            return true;
        }

        bool inMapPlot = WorldMapPlot.For(in layout, in panel, state).Contains(mouseCanvas, 0f);
        if ((leftClickPressed || rightClickPressed) && inMapPlot)
        {
            state.Camera.Stop(now);
        }

        if (leftClickPressed && inMapPlot)
        {
            state.IsPanning = true;
            state.DragMovedBeyondThreshold = false;
            _panAnchorMouse = mouseCanvas;
            _panAnchorTile = state.Camera.Centre;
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
                    float ppt = MathF.Max(0.001f, state.Camera.View(in layout, now).PixelsPerTile);
                    state.Camera.Place(_panAnchorTile - (diff / ppt));
                }
            }
            else
            {
                if (!state.DragMovedBeyondThreshold && inMapPlot)
                {
                    HandleMapCanvasClick(mouseCanvas, state, pins, way, in layout, now);
                    KeepSelectionInSight(state, pins, way, in layout, now);
                }

                state.IsPanning = false;
                state.DragMovedBeyondThreshold = false;
            }
        }

        if (rightClickPressed && inMapPlot)
        {
            WorldMapView view = state.Camera.View(in layout, now);
            if (TryFindPinNear(mouseCanvas, pins, in view, out MapPinEntry? hitPin) && hitPin is not null)
            {
                CommitOrRevertDraftName(state, pins);
                state.SelectPin(hitPin, focusNameEditor: false);
                way.TrackPin(way.ActivePinId == hitPin.Id ? 0 : hitPin.Id);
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
            CommitOrRevertDraftName(state, pins);
            state.OnClosed();
            return false;
        }

        if (state.IsEditingPinName && !panel.NameField.Contains(mouseCanvas))
        {
            CommitOrRevertDraftName(state, pins);
            state.IsEditingPinName = false;
        }

        if (!TryHandleToolbarClick(mouseCanvas, state, playerTile, in layout, now) && !WorldMapSidePanelInput.TryClickInspector(mouseCanvas, state, pins, way, in panel, now))
        {
            WorldMapSidePanelInput.ClickList(mouseCanvas, state, pins, way, in layout, in panel, now);
        }

        return true;
    }

    /// <summary>Gives the chosen pin the name being typed, so the map shows it as it grows.</summary>
    public static void SyncDraftNameLive(WorldMapUiState state, MapPins pins)
    {
        if (state.SelectedPinId != 0 && state.IsNameTyped && !string.IsNullOrWhiteSpace(state.PinName.Text))
        {
            _ = pins.Rename(state.SelectedPinId, state.PinName.Text);
        }
    }

    public static void CommitOrRevertDraftName(WorldMapUiState state, MapPins pins)
    {
        if (state.SelectedPinId == 0 || !state.IsNameTyped)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(state.PinName.Text))
        {
            _ = pins.Rename(state.SelectedPinId, state.PinName.Text);
        }
        else if (!string.IsNullOrEmpty(state.PreEditPinName))
        {
            _ = pins.Rename(state.SelectedPinId, state.PreEditPinName);
        }
    }

    private static bool TryHandleToolbarClick(Vector2 mouseCanvas, WorldMapUiState state, Vector2 playerTile, in WorldMapLayout layout, double now)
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
            state.Camera.GlideTo(playerTile, in layout, now);
            return true;
        }

        if (layout.ZoomInButton.Contains(mouseCanvas))
        {
            state.Camera.Zoom(1, cursor: null, in layout, now);
            return true;
        }

        if (layout.ZoomOutButton.Contains(mouseCanvas))
        {
            state.Camera.Zoom(-1, cursor: null, in layout, now);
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

    // The panel opens over the right of the map: a mark chosen there slides out from under it.
    private static void KeepSelectionInSight(WorldMapUiState state, MapPins pins, WayMarker way, in WorldMapLayout layout, double now)
    {
        WorldMapSidePanel panel = WorldMapSidePanel.For(in layout, pins, way, state);
        (float X, float Y)? tile = panel.Kind switch
        {
            WorldMapInspectorKind.Pin => pins.Find(state.SelectedPinId) is { } pin ? (pin.TileX, pin.TileY) : null,
            WorldMapInspectorKind.Death => way.LastDeathTile,
            WorldMapInspectorKind.None or _ => null,
        };
        if (tile is (float x, float y))
        {
            WorldMapView view = state.Camera.View(in layout, now);
            float hidden = view.Project(x, y).X - (panel.Bounds.X - SightMargin);
            if (hidden > 0f)
            {
                state.Camera.GlideTo(new Vector2(view.CenterTileX + (hidden / MathF.Max(0.001f, view.PixelsPerTile)), view.CenterTileY), in layout, now);
            }
        }
    }

    private static void HandleMapCanvasClick(Vector2 mouseCanvas, WorldMapUiState state, MapPins pins, WayMarker way, in WorldMapLayout layout, double now)
    {
        WorldMapView view = state.Camera.View(in layout, now);
        if (state.ArmedPinIcon is MapPinIconKind armedIcon)
        {
            (float tileX, float tileY) = view.ScreenToTile(mouseCanvas);
            if (pins.Add(tileX, tileY, armedIcon, name: null, activateNavigation: true) is { } created)
            {
                state.SelectPin(created, focusNameEditor: true, startBlankDraft: true);
            }

            return;
        }

        if (TryFindPinNear(mouseCanvas, pins, in view, out MapPinEntry? hitPin) && hitPin is not null)
        {
            state.SelectPin(hitPin, focusNameEditor: false);
            return;
        }

        if (way.LastDeathTile is (float dx, float dy))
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

    private static bool TryFindPinNear(Vector2 mouseCanvas, MapPins pins, in WorldMapView view, out MapPinEntry? match)
    {
        const float maxDistSq = 15f * 15f;
        float bestDist = maxDistSq;
        match = null;
        ReadOnlyCollection<MapPinEntry> all = pins.All;
        for (int i = 0; i < all.Count; i++)
        {
            Vector2 p = view.Project(all[i].TileX, all[i].TileY);
            float d = Vector2.DistanceSquared(p, mouseCanvas);
            if (d <= bestDist)
            {
                bestDist = d;
                match = all[i];
            }
        }

        return match is not null;
    }
}
