// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.ObjectModel;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Graphics.Batching.Common;
using Carbon.Desktop.Hud.Minimap.Pins;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>
/// The pointer and the wheel over the World Map: panning, zooming, the toolbar and the side panel.
/// </summary>
internal sealed class WorldMapInputController
{
    private const float PanThresholdSq = 25f;
    private const float SightMargin = 40f;

    private Vector2 _panAnchorMouse;
    private float _panAnchorTileX;
    private float _panAnchorTileY;

    /// <summary>Scrolls the pin list under the cursor, or zooms the map about it; a positive notch turns toward the player.</summary>
    public static bool HandleWheel(int notches, Vector2 mouse, WorldMapUiState state, ExploredMapArchive archive, MapPins pins, int viewportWidth, int viewportHeight)
    {
        if (notches == 0)
        {
            return false;
        }

        WorldMapLayout layout = WorldMapLayout.Compute(viewportWidth, viewportHeight);
        WorldMapSidePanel panel = WorldMapSidePanel.For(in layout, archive, pins, state);
        if (panel.Bounds.Contains(mouse))
        {
            _ = state.PinList.Step(notches);
            return true;
        }

        if (!WorldMapPlot.For(in layout, in panel, state).Contains(mouse, 0f))
        {
            return false;
        }

        (float anchorX, float anchorY) = state.View(in layout).ScreenToTile(mouse);
        state.AdjustZoom(-notches);
        (float shiftedX, float shiftedY) = state.View(in layout).ScreenToTile(mouse);
        state.CenterTileX += anchorX - shiftedX;
        state.CenterTileY += anchorY - shiftedY;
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
        ExploredMapArchive archive,
        MapPins pins,
        IWorldTerrainView world,
        int viewportWidth,
        int viewportHeight,
        double now)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(archive);
        ArgumentNullException.ThrowIfNull(pins);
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

        WorldMapSidePanel panel = WorldMapSidePanel.For(in layout, archive, pins, state);
        RectangleF track = panel.ScrollTrack;
        if (state.PinScroll.HandlePointer(in track, panel.List.Range, mouseCanvas, leftClickPressed, leftMouseDown))
        {
            return true;
        }

        bool inMapPlot = WorldMapPlot.For(in layout, in panel, state).Contains(mouseCanvas, 0f);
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
                    WorldMapView view = state.View(in layout);
                    float ppt = MathF.Max(0.001f, view.PixelsPerTile);
                    state.CenterTileX = _panAnchorTileX - (diff.X / ppt);
                    state.CenterTileY = _panAnchorTileY - (diff.Y / ppt);
                }
            }
            else
            {
                if (!state.DragMovedBeyondThreshold && inMapPlot)
                {
                    HandleMapCanvasClick(mouseCanvas, state, archive, pins, in layout);
                    KeepSelectionInSight(state, archive, pins, in layout);
                }

                state.IsPanning = false;
                state.DragMovedBeyondThreshold = false;
            }
        }

        if (rightClickPressed && inMapPlot)
        {
            WorldMapView view = state.View(in layout);
            if (TryFindPinNear(mouseCanvas, pins, in view, out MapPinEntry? hitPin) && hitPin is not null)
            {
                CommitOrRevertDraftName(state, pins);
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
            CommitOrRevertDraftName(state, pins);
            state.OnClosed();
            return false;
        }

        if (state.IsEditingPinName && !panel.NameField.Contains(mouseCanvas))
        {
            CommitOrRevertDraftName(state, pins);
            state.IsEditingPinName = false;
        }

        if (!TryHandleToolbarClick(mouseCanvas, state, playerTile, in layout) && !TryHandleInspectorClick(mouseCanvas, state, archive, pins, in panel, now))
        {
            HandleListClick(mouseCanvas, state, archive, pins, in panel, now);
        }

        return true;
    }

    /// <summary>Gives the chosen pin the name being typed, so the map shows it as it grows.</summary>
    public static void SyncDraftNameLive(WorldMapUiState state, MapPins pins)
    {
        if (state.SelectedPinId != 0 && !string.IsNullOrWhiteSpace(state.PinName.Text))
        {
            _ = pins.Rename(state.SelectedPinId, state.PinName.Text);
        }
    }

    public static void CommitOrRevertDraftName(WorldMapUiState state, MapPins pins)
    {
        if (state.SelectedPinId == 0)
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

    private static bool TryHandleInspectorClick(
        Vector2 mouseCanvas, WorldMapUiState state, ExploredMapArchive archive, MapPins pins, in WorldMapSidePanel panel, double now)
    {
        if (panel.Kind == WorldMapInspectorKind.Pin && pins.Find(state.SelectedPinId) is { } pin)
        {
            if (panel.NameField.Contains(mouseCanvas))
            {
                state.SelectPin(pin, focusNameEditor: true);
                return true;
            }

            for (int i = 0; i < WorldMapLayout.PinIconCount; i++)
            {
                if (panel.IconButton(i).Contains(mouseCanvas))
                {
                    _ = pins.SetIcon(pin.Id, (MapPinIconKind)i);
                    return true;
                }
            }

            if (panel.TrackButton.Contains(mouseCanvas))
            {
                archive.SetActivePin(archive.ActivePinId == pin.Id ? 0 : pin.Id);
                return true;
            }

            if (panel.DeleteButton.Contains(mouseCanvas))
            {
                Delete(state, archive, pins, pin.Id, now);
                return true;
            }
        }
        else if (panel.Kind == WorldMapInspectorKind.Death)
        {
            if (panel.TrackButton.Contains(mouseCanvas))
            {
                archive.SetTrackDeathMarker(!archive.IsTrackingDeath);
                return true;
            }

            if (panel.DeleteButton.Contains(mouseCanvas))
            {
                Delete(state, archive, pins, WorldMapUiState.DeathMarker, now);
                return true;
            }
        }

        return false;
    }

    // A pin is gone for good, so the first press only asks.
    private static void Delete(WorldMapUiState state, ExploredMapArchive archive, MapPins pins, long subject, double now)
    {
        if (!state.PinDelete.Press(subject, now))
        {
            return;
        }

        if (subject == WorldMapUiState.DeathMarker)
        {
            archive.ClearDeathMarker();
            state.SelectedDeathMarker = false;
            return;
        }

        bool chosen = state.SelectedPinId == subject;
        _ = pins.Remove(subject);
        if (chosen)
        {
            state.SelectPin(null);
        }
    }

    private static void HandleListClick(Vector2 mouseCanvas, WorldMapUiState state, ExploredMapArchive archive, MapPins pins, in WorldMapSidePanel panel, double now)
    {
        if (!panel.List.TryHit(mouseCanvas, out int index) || !panel.List.TryGetRect(index, out RectangleF row))
        {
            return;
        }

        int deathRows = WorldMapSidePanel.DeathRows(archive);
        bool cross = WorldMapSidePanel.RowDelete(in row).Contains(mouseCanvas);
        if (index < deathRows)
        {
            if (cross)
            {
                Delete(state, archive, pins, WorldMapUiState.DeathMarker, now);
                return;
            }

            state.SelectPin(null);
            state.SelectedDeathMarker = true;
            if (archive.LastDeathTile is (float dx, float dy))
            {
                state.CenterOnTile(dx, dy);
            }

            return;
        }

        MapPinEntry pin = pins.All[index - deathRows];
        if (cross)
        {
            Delete(state, archive, pins, pin.Id, now);
            return;
        }

        state.SelectPin(pin, focusNameEditor: false);
        state.CenterOnTile(pin.TileX, pin.TileY);
    }

    // The panel opens over the right of the map: a mark chosen there slides out from under it.
    private static void KeepSelectionInSight(WorldMapUiState state, ExploredMapArchive archive, MapPins pins, in WorldMapLayout layout)
    {
        WorldMapSidePanel panel = WorldMapSidePanel.For(in layout, archive, pins, state);
        (float X, float Y)? tile = panel.Kind switch
        {
            WorldMapInspectorKind.Pin => pins.Find(state.SelectedPinId) is { } pin ? (pin.TileX, pin.TileY) : null,
            WorldMapInspectorKind.Death => archive.LastDeathTile,
            WorldMapInspectorKind.None or _ => null,
        };
        if (tile is (float x, float y))
        {
            WorldMapView view = state.View(in layout);
            float hidden = view.Project(x, y).X - (panel.Bounds.X - SightMargin);
            if (hidden > 0f)
            {
                state.CenterTileX += hidden / MathF.Max(0.001f, view.PixelsPerTile);
            }
        }
    }

    private static void HandleMapCanvasClick(Vector2 mouseCanvas, WorldMapUiState state, ExploredMapArchive archive, MapPins pins, in WorldMapLayout layout)
    {
        WorldMapView view = state.View(in layout);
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
