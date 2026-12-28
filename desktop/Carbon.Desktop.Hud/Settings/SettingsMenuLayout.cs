// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;
using static Carbon.Desktop.Hud.Settings.SettingsModalLayout;

namespace Carbon.Desktop.Hud.Settings;

/// <summary>Which buttons the Game Menu shows and where.</summary>
internal static class SettingsMenuLayout
{
    /// <summary>
    /// Gets whether the menu shows <paramref name="entry"/>: the run can be left, only a server has an account, only a local
    /// world can be paused.
    /// </summary>
    public static bool Shows(SettingsMenuEntry entry, bool inRun, bool isSingleplayer) => entry switch
    {
        SettingsMenuEntry.LeaveRun => inRun,
        SettingsMenuEntry.PauseWhenAway => isSingleplayer,
        SettingsMenuEntry.Account or SettingsMenuEntry.SignOut => !isSingleplayer,
        SettingsMenuEntry.BackToGame or SettingsMenuEntry.Options or SettingsMenuEntry.Audio or SettingsMenuEntry.Controls
            or SettingsMenuEntry.Language or SettingsMenuEntry.Mods or SettingsMenuEntry.ReturnToTitle or _ => true,
    };

    public static RectangleF Rect(SettingsMenuEntry entry, float ox, float oy, bool inRun, bool isSingleplayer = false) => entry switch
    {
        SettingsMenuEntry.BackToGame => GetMenuBackToGameRect(ox, oy),
        SettingsMenuEntry.Options => GetMenuOptionsRect(ox, oy),
        SettingsMenuEntry.Audio => GetMenuAudioRect(ox, oy),
        SettingsMenuEntry.Controls => GetMenuControlsRect(ox, oy),
        SettingsMenuEntry.Language => GetMenuLanguageRect(ox, oy),
        SettingsMenuEntry.Mods => GetMenuModsRect(ox, oy, inRun),
        SettingsMenuEntry.LeaveRun => GetMenuLeaveRunRect(ox, oy),
        SettingsMenuEntry.PauseWhenAway => GetMenuPauseWhenAwayRect(ox, oy),
        SettingsMenuEntry.ReturnToTitle => GetMenuReturnToTitleRect(ox, oy, isSingleplayer),
        SettingsMenuEntry.Account => GetMenuAccountRect(ox, oy),
        SettingsMenuEntry.SignOut or _ => GetMenuSignOutRect(ox, oy),
    };
}
