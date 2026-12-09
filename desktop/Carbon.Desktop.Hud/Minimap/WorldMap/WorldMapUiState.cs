// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Text;
using Carbon.Desktop.Hud.Minimap.Pins;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>
/// Interactive UI state for the expanded World Map modal (center camera, zoom, selected pin icon tool,
/// selected existing pin, inline pin-name editor, and icon visibility filters). Needs no OpenGL context.
/// </summary>
public sealed class WorldMapUiState
{
    /// <summary>Maximum characters permitted in a custom pin label.</summary>
    public const int MaxPinNameLength = 24;

    /// <summary>Default world map view radius in world tiles.</summary>
    public const float DefaultRadiusTiles = 72f;

    /// <summary>Closest allowed zoom radius in world tiles.</summary>
    public const float MinRadiusTiles = 24f;

    /// <summary>Farthest allowed zoom radius in world tiles.</summary>
    public const float MaxRadiusTiles = 640f;

    private readonly StringBuilder _pinNameBuffer = new(MaxPinNameLength);

    /// <summary>Current camera center tile X when panning the World Map.</summary>
    public float CenterTileX { get; set; }

    /// <summary>Current camera center tile Y when panning the World Map.</summary>
    public float CenterTileY { get; set; }

    /// <summary>Half-height/width coverage in tiles at the current zoom level.</summary>
    public float RadiusTiles { get; set; } = DefaultRadiusTiles;

    /// <summary>Whether the camera has been centered around the player for the current open session.</summary>
    public bool HasInitializedView { get; set; }

    /// <summary>
    /// Currently armed pin icon selected from the toolbar before clicking on the map, or <see langword="null"/> when
    /// browsing/panning in pointer mode.
    /// </summary>
    public MapPinIconKind? ArmedPinIcon { get; set; }

    /// <summary>Pin ID currently selected for renaming, icon change, tracking, or deletion (<c>0</c> when none).</summary>
    public long SelectedPinId { get; set; }

    /// <summary>Whether the Last Death marker row is currently selected.</summary>
    public bool SelectedDeathMarker { get; set; }

    /// <summary>Gets or sets whether the pin-name text box currently captures keyboard typing.</summary>
    public bool IsEditingPinName { get; set; }

    /// <summary>Whether live monsters/bosses/players show on the World Map.</summary>
    public bool ShowMonsters { get; set; } = true;

    /// <summary>Whether discovered villages/shrines/NPCs show on the World Map.</summary>
    public bool ShowLandmarks { get; set; } = true;

    /// <summary>Whether player pins and the death marker show on the World Map.</summary>
    public bool ShowPins { get; set; } = true;

    /// <summary>Gets or sets whether the legend card is shown over the map.</summary>
    public bool ShowLegend { get; set; } = true;

    /// <summary>Gets or sets whether the mouse button is actively dragging to pan the World Map canvas.</summary>
    public bool IsPanning { get; set; }

    /// <summary>Gets or sets whether a pointer press crossed the pan drag threshold (suppressing placement click on release).</summary>
    public bool DragMovedBeyondThreshold { get; set; }

    /// <summary>Sidebar pin-list scroll offset (first visible row).</summary>
    public int PinListScrollOffset { get; set; }

    /// <summary>Saved pin name prior to starting inline editing so an empty edit can revert cleanly.</summary>
    public string PreEditPinName { get; private set; } = string.Empty;

    /// <summary>Gets the character count currently inside the pin-name buffer without allocating a string.</summary>
    public int PinNameDraftLength => _pinNameBuffer.Length;

    /// <summary>Current text inside the pin-name editor.</summary>
    public string PinNameDraft => _pinNameBuffer.ToString();

    /// <summary>Centers the World Map view on the supplied world coordinates.</summary>
    public void CenterOnTile(float tileX, float tileY)
    {
        this.CenterTileX = tileX;
        this.CenterTileY = tileY;
        this.HasInitializedView = true;
    }

    /// <summary>Adjusts zoom smoothly while clamping to allowed bounds.</summary>
    public void AdjustZoom(int steps)
    {
        if (steps == 0)
        {
            return;
        }

        float factor = MathF.Pow(0.84f, steps);
        this.RadiusTiles = Math.Clamp(this.RadiusTiles * factor, MinRadiusTiles, MaxRadiusTiles);
    }

    /// <summary>Selects a pin and populates the name editor buffer.</summary>
    public void SelectPin(MapPinEntry? pin, bool focusNameEditor = false, bool startBlankDraft = false)
    {
        this.SelectedDeathMarker = false;
        if (pin is null)
        {
            this.SelectedPinId = 0;
            this.IsEditingPinName = false;
            this.PreEditPinName = string.Empty;
            _ = _pinNameBuffer.Clear();
            return;
        }

        this.SelectedPinId = pin.Id;
        this.PreEditPinName = pin.Name;
        _ = _pinNameBuffer.Clear();
        if (!startBlankDraft)
        {
            _ = _pinNameBuffer.Append(pin.Name);
        }

        this.IsEditingPinName = focusNameEditor;
    }

    /// <summary>Appends a typed character to the pin-name editor when focused.</summary>
    public bool AppendChar(char ch)
    {
        if (!this.IsEditingPinName || char.IsControl(ch) || _pinNameBuffer.Length >= MaxPinNameLength)
        {
            return false;
        }

        _ = _pinNameBuffer.Append(ch);
        return true;
    }

    /// <summary>Removes the trailing character from the pin-name editor when focused.</summary>
    public bool Backspace()
    {
        if (!this.IsEditingPinName || _pinNameBuffer.Length == 0)
        {
            return false;
        }

        _ = _pinNameBuffer.Remove(_pinNameBuffer.Length - 1, 1);
        return true;
    }

    /// <summary>Clears transient drag/editing flags when closing the modal.</summary>
    public void OnClosed()
    {
        this.IsEditingPinName = false;
        this.IsPanning = false;
        this.DragMovedBeyondThreshold = false;
    }
}
