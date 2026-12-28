// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Settings;

/// <summary>
/// Pages of the in-game Pause &amp; Options modal (<see cref="SettingsModalWidget"/>).
/// </summary>
public enum SettingsPage : byte
{
    /// <summary>Top-level pause menu (<c>Back to Game</c>, <c>Options</c>, <c>Controls</c>, <c>Back to Title</c>).</summary>
    Menu = 0,

    /// <summary>Display and accessibility options page.</summary>
    Options = 1,

    /// <summary>Keybindings and controls reference page.</summary>
    Controls = 2,

    /// <summary>Volume sliders, music and mute switches, output device (ADR-057).</summary>
    Audio = 3,

    /// <summary>Server-synced mods and local mod/resource-pack priority and toggles (ADR-071).</summary>
    Mods = 4,

    /// <summary>The account of a server: change the password or sign out other devices (ADR-127).</summary>
    Account = 5,

    /// <summary>The door of a local world: open to the local network, the addresses and the guests (ADR-203).</summary>
    Lan = 6,
}
