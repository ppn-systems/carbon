// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Hud.Minimap.Markers;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>Clicks on the side panel: the chosen mark's controls above and the saved pins below.</summary>
internal static class WorldMapSidePanelInput
{
    /// <summary>Takes a click on the chosen pin or death marker; false when it hit none of their controls.</summary>
    public static bool TryClickInspector(
        Vector2 mouseCanvas, WorldMapUiState state, MapPins pins, WayMarker way, in WorldMapSidePanel panel, double now)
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
                way.TrackPin(way.ActivePinId == pin.Id ? 0 : pin.Id);
                return true;
            }

            if (panel.DeleteButton.Contains(mouseCanvas))
            {
                Delete(state, pins, way, pin.Id, now);
                return true;
            }
        }
        else if (panel.Kind == WorldMapInspectorKind.Death)
        {
            if (panel.TrackButton.Contains(mouseCanvas))
            {
                way.TrackDeath(!way.IsTrackingDeath);
                return true;
            }

            if (panel.DeleteButton.Contains(mouseCanvas))
            {
                Delete(state, pins, way, WorldMapUiState.DeathMarker, now);
                return true;
            }
        }

        return false;
    }

    // A pin is gone for good, so the first press only asks.
    private static void Delete(WorldMapUiState state, MapPins pins, WayMarker way, long subject, double now)
    {
        if (!state.PinDelete.Press(subject, now))
        {
            return;
        }

        if (subject == WorldMapUiState.DeathMarker)
        {
            way.ClearDeath();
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

    /// <summary>Takes a click on a row of the saved pins: it chooses the mark, or deletes it at the row's cross.</summary>
    public static void ClickList(
        Vector2 mouseCanvas, WorldMapUiState state, MapPins pins, WayMarker way, in WorldMapLayout layout, in WorldMapSidePanel panel, double now)
    {
        if (!panel.List.TryHit(mouseCanvas, out int index) || !panel.List.TryGetRect(index, out RectangleF row))
        {
            return;
        }

        int deathRows = WorldMapSidePanel.DeathRows(way);
        bool cross = WorldMapSidePanel.RowDelete(in row).Contains(mouseCanvas);
        if (index < deathRows)
        {
            if (cross)
            {
                Delete(state, pins, way, WorldMapUiState.DeathMarker, now);
                return;
            }

            state.SelectPin(null);
            state.SelectedDeathMarker = true;
            if (way.LastDeathTile is (float dx, float dy))
            {
                state.Camera.GlideTo(new Vector2(dx, dy), in layout, now);
            }

            return;
        }

        MapPinEntry pin = pins.All[index - deathRows];
        if (cross)
        {
            Delete(state, pins, way, pin.Id, now);
            return;
        }

        state.SelectPin(pin, focusNameEditor: false);
        state.Camera.GlideTo(new Vector2(pin.TileX, pin.TileY), in layout, now);
    }
}
