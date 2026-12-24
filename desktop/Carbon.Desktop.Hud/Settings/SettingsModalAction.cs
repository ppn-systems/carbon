// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Settings;

/// <summary>Resulting system action from clicking inside the Minecraft-style Pause &amp; Options modal (<c>[ESC]</c>).</summary>
public enum SettingsModalAction : byte
{
    /// <summary>No system exit or resume triggered.</summary>
    None = 0,

    /// <summary>Handled toggle/page transition internally and persisted settings if changed.</summary>
    SettingChanged = 1,

    /// <summary>Zoom preset changed so caller should update camera zoom.</summary>
    ZoomChanged = 2,

    /// <summary>Closes the Pause modal and resumes gameplay.</summary>
    Resume = 3,

    /// <summary>Disconnects cleanly and returns to the title screen without forgetting login.</summary>
    ReturnToTitle = 4,

    /// <summary>Toggles singleplayer Allow Cheats live in-game and persists it to world.ini.</summary>
    ToggleLocalCheats = 5,

    /// <summary>Persists <c>mods/mods.json</c> changes and hot-reloads client mod resource overlays (ADR-071).</summary>
    ModsChanged = 6,

    /// <summary>Toggles singleplayer Survival/Creative mode when Allow Cheats is active (ADR-078).</summary>
    ToggleLocalGameMode = 7,

    /// <summary>Forgets this server's saved login and returns to the title screen (ADR-037 D4).</summary>
    SignOut = 9,

    /// <summary>Player clicked the locked GameMode toggle in a singleplayer world without Allow Cheats (ADR-078).</summary>
    LockedGameModeAttempt = 8,

    /// <summary>Leaves the tower or rift run, asked twice.</summary>
    LeaveRun = 10,

    /// <summary>The Account page holds a filled request for the server (ADR-127).</summary>
    AccountRequest = 11,
}
