// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Rendering.Hud;

/// <summary>Resulting system action from clicking inside the Settings &amp; Controls modal (<c>[ESC]</c>).</summary>
public enum SettingsModalAction : byte
{
    /// <summary>No system exit or resume triggered.</summary>
    None = 0,

    /// <summary>Handled toggle/tab state update internally and persisted settings.</summary>
    SettingChanged = 1,

    /// <summary>Zoom preset changed so caller should update camera zoom.</summary>
    ZoomChanged = 2,

    /// <summary>Closes the Settings modal and resumes gameplay.</summary>
    Resume = 3,

    /// <summary>Logs out to character selection / login screen.</summary>
    Logout = 4,

    /// <summary>Exits the desktop client application.</summary>
    Quit = 5,
}
