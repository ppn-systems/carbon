// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Settings;

/// <summary>What a settings row holds at its right end.</summary>
internal enum SettingRowKind
{
    /// <summary>A check box.</summary>
    Switch,

    /// <summary>The chosen value in words.</summary>
    Choice,

    /// <summary>A volume slider with its number.</summary>
    Volume,
}
