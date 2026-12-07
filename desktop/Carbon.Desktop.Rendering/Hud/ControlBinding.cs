// Copyright (c) 2026 PPN Systems. All rights reserved.

using Silk.NET.Input;

namespace Carbon.Desktop.Rendering.Hud;

/// <summary>
/// One player action as the Controls page lists it: the key that triggers it, and the localization keys of its keycap
/// and action labels. <see cref="Key"/> is <see cref="Key.Unknown"/> for an action bound to several keys or to the
/// mouse (Move, Attack, Select Slot).
/// </summary>
/// <param name="Key">The single key that triggers the action, or <see cref="Key.Unknown"/>.</param>
/// <param name="KeyLabel">Localization key of the keycap text.</param>
/// <param name="ActionLabel">Localization key of the action name.</param>
public readonly record struct ControlBinding(Key Key, string KeyLabel, string ActionLabel);
