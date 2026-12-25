// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Hud.Rift;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Hud.Minimap.Pins;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>
/// Interactive UI state for the expanded World Map modal (center camera, zoom, selected pin icon tool,
/// selected existing pin, inline pin-name editor, and icon visibility filters). Needs no OpenGL context.
/// </summary>
public sealed class WorldMapUiState
{
    /// <summary>Default world map view radius in world tiles.</summary>
    public const float DefaultRadiusTiles = 72f;

    /// <summary>Closest allowed zoom radius in world tiles.</summary>
    public const float MinRadiusTiles = 24f;

    /// <summary>Farthest allowed zoom radius in world tiles.</summary>
    public const float MaxRadiusTiles = 640f;

    /// <summary>What the delete question is about when it is the death marker.</summary>
    internal const long DeathMarker = -1L;

    /// <summary>Current camera center tile X when panning the World Map.</summary>
    public float CenterTileX { get; set; }

    /// <summary>Current camera center tile Y when panning the World Map.</summary>
    public float CenterTileY { get; set; }

    /// <summary>Half-height/width coverage in tiles at the current zoom level.</summary>
    public float RadiusTiles { get; set; } = DefaultRadiusTiles;

    /// <summary>Gets or sets the animation time the map was opened at; <see langword="null"/> until it is first drawn.</summary>
    internal float? OpenedAt { get; set; }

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

    /// <summary>Initializes a new instance of the <see cref="WorldMapUiState"/> class.</summary>
    public WorldMapUiState() => this.PinName.Typed += () => this.IsNameTyped = true;

    /// <summary>
    /// Gets whether the player has typed in the name box since the pin in it was chosen. A name is written only then, so
    /// a box that was merely filled never renames a pin.
    /// </summary>
    internal bool IsNameTyped { get; private set; }

    /// <summary>The name of the chosen pin as it is typed.</summary>
    public TextFieldBuffer PinName { get; } = new(MapPinEntry.MaxNameLength);

    /// <summary>Gets or sets whether the pin-name field takes the keyboard.</summary>
    public bool IsEditingPinName
    {
        get => this.PinName.IsFocused;
        set => this.PinName.IsFocused = value;
    }

    /// <summary>The first and the number of the pin list's rows.</summary>
    internal ScrollRange PinList { get; } = new();

    /// <summary>The bar beside the pin list.</summary>
    internal UiScrollBar PinScroll { get; } = new();

    /// <summary>The question before a pin is deleted.</summary>
    internal AskFirst<long> PinDelete { get; } = new(LeaveConfirm.MaxSeconds);

    /// <summary>Whether live monsters/bosses/players show on the World Map.</summary>
    public bool ShowMonsters { get; set; } = true;

    /// <summary>Whether discovered villages/shrines/NPCs show on the World Map.</summary>
    public bool ShowLandmarks { get; set; } = true;

    /// <summary>Whether player pins and the death marker show on the World Map.</summary>
    public bool ShowPins { get; set; } = true;

    /// <summary>Gets or sets whether the legend card is shown over the map.</summary>
    public bool ShowLegend { get; set; }

    /// <summary>Gets or sets whether the mouse button is actively dragging to pan the World Map canvas.</summary>
    public bool IsPanning { get; set; }

    /// <summary>Gets or sets whether a pointer press crossed the pan drag threshold (suppressing placement click on release).</summary>
    public bool DragMovedBeyondThreshold { get; set; }

    /// <summary>Saved pin name prior to starting inline editing so an empty edit can revert cleanly.</summary>
    public string PreEditPinName { get; private set; } = string.Empty;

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

    /// <summary>Selects a pin and fills the name field.</summary>
    public void SelectPin(MapPinEntry? pin, bool focusNameEditor = false, bool startBlankDraft = false)
    {
        this.SelectedDeathMarker = false;
        this.SelectedPinId = pin?.Id ?? 0;
        this.PreEditPinName = pin?.Name ?? string.Empty;
        this.PinName.SetText(startBlankDraft ? string.Empty : this.PreEditPinName);
        this.IsNameTyped = false;
        this.IsEditingPinName = pin is not null && focusNameEditor;
    }

    /// <summary>A choice belongs to its map: drops the chosen mark, the name box and the open question.</summary>
    internal void ForgetChoice()
    {
        this.SelectPin(null);
        this.PinDelete.Reset();
    }

    /// <summary>Gets whether the next press on <paramref name="subject"/>'s delete button deletes it.</summary>
    internal bool IsAskingToDelete(long subject, double now) => this.PinDelete.IsAsking(now) && this.PinDelete.WasAskedAbout(subject);

    /// <summary>Clears drag, typing and the open question when the window closes.</summary>
    public void OnClosed()
    {
        this.IsEditingPinName = false;
        this.IsPanning = false;
        this.DragMovedBeyondThreshold = false;
        this.PinDelete.Reset();
    }

    /// <summary>
    /// Gets the view the map shows in <paramref name="layout"/>, and holds the kept zoom at the farthest one that view may
    /// have, so that the next step in answers at once.
    /// </summary>
    internal WorldMapView View(in WorldMapLayout layout)
    {
        this.RadiusTiles = Math.Min(this.RadiusTiles, WorldMapZoomLimit.MaxRadius(in layout.MapViewport));
        return new(this.CenterTileX, this.CenterTileY, this.RadiusTiles, layout.MapViewport);
    }
}
