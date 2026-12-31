// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Hud.Activities.Rift;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Controls.Text;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>
/// The player's choices on the expanded World Map (selected pin icon tool, selected existing pin, inline pin-name
/// editor, and icon visibility filters); where it looks is its <see cref="Camera"/>. Needs no OpenGL context.
/// </summary>
public sealed class WorldMapUiState
{
    /// <summary>What the delete question is about when it is the death marker.</summary>
    internal const long DeathMarker = -1L;

    /// <summary>Gets where the map looks and how close.</summary>
    public WorldMapCamera Camera { get; } = new();

    /// <summary>Gets or sets the animation time the map was opened at; <see langword="null"/> until it is first drawn.</summary>
    internal float? OpenedAt { get; set; }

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
}
