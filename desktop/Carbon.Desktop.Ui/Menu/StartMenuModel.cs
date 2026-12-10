// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Ui.Menu.Widgets;

namespace Carbon.Desktop.Ui.Menu;

/// <summary>
/// Focus and action model for the Minecraft-style Title Screen (ADR-064, ADR-074):
/// Singleplayer, Multiplayer, then Language / Options / Quit Game / Profile (Skin).
/// </summary>
internal sealed class StartMenuModel
{
    private static readonly StartMenuAction[] s_actions =
    [
        StartMenuAction.Singleplayer,
        StartMenuAction.Multiplayer,
        StartMenuAction.Language,
        StartMenuAction.Options,
        StartMenuAction.Quit,
        StartMenuAction.Profile,
    ];

    /// <summary>Gets all title screen actions in keyboard focus order.</summary>
    public IReadOnlyList<StartMenuAction> Actions => s_actions;

    /// <summary>Gets the keyboard focus order.</summary>
    public IReadOnlyList<StartMenuAction> FocusOrder => s_actions;

    /// <summary>Gets or sets the action currently with keyboard focus.</summary>
    public StartMenuAction Focus { get; set; } = StartMenuAction.Singleplayer;

    /// <summary>Moves keyboard focus forward (or backward with <paramref name="reverse"/>), wrapping.</summary>
    public void MoveFocus(bool reverse) => this.Focus = FocusRing.Next(s_actions, this.Focus, reverse);
}
