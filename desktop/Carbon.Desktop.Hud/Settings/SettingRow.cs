// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Hud.Settings;

/// <summary>
/// One setting as a player sees it: its name, what it shows and what a press does. The pause menu's pages and the menu's
/// hub tiles read the same rows.
/// </summary>
internal sealed class SettingRow
{
    private readonly Func<string> _value;
    private readonly Func<bool> _isOn;
    private readonly Func<SettingsModalAction> _press;
    private readonly Func<int> _level;
    private readonly Func<int, bool> _setLevel;

    private SettingRow(
        string labelKey, SettingRowKind kind, Func<string>? value, Func<bool>? isOn, Func<SettingsModalAction>? press, Func<int>? level, Func<int, bool>? setLevel)
    {
        this.LabelKey = labelKey;
        this.Kind = kind;
        _value = value ?? (static () => string.Empty);
        _isOn = isOn ?? (static () => false);
        _press = press ?? (static () => SettingsModalAction.None);
        _level = level ?? (static () => 0);
        _setLevel = setLevel ?? (static _ => false);
    }

    /// <summary>Gets the localization key of the row's name.</summary>
    public string LabelKey { get; }

    /// <summary>Gets what the row holds.</summary>
    public SettingRowKind Kind { get; }

    /// <summary>Gets the words of a choice.</summary>
    public string Value => _value();

    /// <summary>Gets whether a switch is on.</summary>
    public bool IsOn => _isOn();

    /// <summary>Gets the volume of a slider.</summary>
    public int Level => _level();

    /// <summary>A yes or no.</summary>
    public static SettingRow Switch(string labelKey, Func<bool> isOn, Action toggle, SettingsModalAction action = SettingsModalAction.SettingChanged) =>
        new(labelKey, SettingRowKind.Switch, null, isOn, Do(toggle, action), null, null);

    /// <summary>A value a press takes the next of.</summary>
    public static SettingRow Choice(string labelKey, Func<string> value, Action next, SettingsModalAction action = SettingsModalAction.SettingChanged) =>
        new(labelKey, SettingRowKind.Choice, value, null, Do(next, action), null, null);

    /// <summary>A volume.</summary>
    /// <param name="labelKey">The localization key of the row's name.</param>
    /// <param name="level">Reads the volume.</param>
    /// <param name="setLevel">Sets it without saving; <see langword="true"/> when it changed.</param>
    public static SettingRow Volume(string labelKey, Func<int> level, Func<int, bool> setLevel) =>
        new(labelKey, SettingRowKind.Volume, null, null, null, level, setLevel);

    /// <summary>Does what a press on the row does.</summary>
    public SettingsModalAction Press() => _press();

    /// <summary>Sets a slider without saving; <see langword="true"/> when the volume changed.</summary>
    public bool SetLevel(int level) => _setLevel(level);

    private static Func<SettingsModalAction> Do(Action change, SettingsModalAction action) => () =>
    {
        change();
        return action;
    };
}
