// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;

namespace Carbon.Desktop.Hud.Economy.Storage;

/// <summary>Client-only state of the guild vault window: tab, log scroll, drag and the donation awaiting a second click.</summary>
public sealed class GuildVaultViewState
{
    /// <summary>Gets the window's cached strings.</summary>
    internal GuildVaultLabels Labels { get; } = new();

    /// <summary>Gets the log's scroll bar and where it stands.</summary>
    internal UiScrollBar LogBar { get; } = new();

    /// <summary>Gets which log lines show.</summary>
    internal ScrollRange LogRange { get; } = new();

    /// <summary>Gets or sets whether the log tab is shown.</summary>
    public bool ShowLog { get; set; }

    /// <summary>Gets or sets the first log line shown.</summary>
    public int LogScroll { get; set; }

    /// <summary>Gets or sets the donate button clicked once, or -1: gold cannot be taken back, so it takes two clicks.</summary>
    public int ConfirmDonate { get; set; } = -1;

    /// <summary>Gets or sets the bag slot being dragged, or -1.</summary>
    public int DragBagSlot { get; set; } = -1;

    /// <summary>Gets or sets the vault slot being dragged, or -1.</summary>
    public int DragVaultSlot { get; set; } = -1;

    /// <summary>Back to the items tab with nothing pending.</summary>
    public void Reset()
    {
        this.ShowLog = false;
        this.LogScroll = 0;
        this.ConfirmDonate = -1;
        this.DragBagSlot = -1;
        this.DragVaultSlot = -1;
    }
}
