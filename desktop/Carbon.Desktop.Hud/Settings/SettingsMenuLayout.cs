// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;
using static Carbon.Desktop.Hud.Settings.SettingsModalLayout;

namespace Carbon.Desktop.Hud.Settings;

/// <summary>Which buttons the Game Menu shows and where.</summary>
internal static class SettingsMenuLayout
{
    /// <summary>
    /// Gets whether the menu shows <paramref name="entry"/>: the run can be left, only a server has an account, only the
    /// owner of a world has its door, and another hero is played only where there can be one (ADR-204 D3).
    /// </summary>
    public static bool Shows(SettingsMenuEntry entry, bool inRun, bool isOwnWorld, bool canChangeHero = false) => entry switch
    {
        SettingsMenuEntry.LeaveRun => inRun,
        SettingsMenuEntry.Account or SettingsMenuEntry.SignOut => !isOwnWorld,
        SettingsMenuEntry.Lan => isOwnWorld,
        SettingsMenuEntry.ChangeHero => canChangeHero,
        SettingsMenuEntry.BackToGame or SettingsMenuEntry.Options or SettingsMenuEntry.Audio or SettingsMenuEntry.Controls
            or SettingsMenuEntry.Language or SettingsMenuEntry.Mods or SettingsMenuEntry.ReturnToTitle or _ => true,
    };

    public static RectangleF Rect(SettingsMenuEntry entry, float ox, float oy, bool inRun, bool isOwnWorld = false, bool canChangeHero = false) => entry switch
    {
        SettingsMenuEntry.BackToGame => GetMenuBackToGameRect(ox, oy),
        SettingsMenuEntry.Options => GetMenuOptionsRect(ox, oy),
        SettingsMenuEntry.Audio => GetMenuAudioRect(ox, oy),
        SettingsMenuEntry.Controls => GetMenuControlsRect(ox, oy),
        SettingsMenuEntry.Language => GetMenuLanguageRect(ox, oy),
        SettingsMenuEntry.Mods => GetMenuModsRect(ox, oy, inRun),
        SettingsMenuEntry.LeaveRun => GetMenuLeaveRunRect(ox, oy),
        SettingsMenuEntry.Lan => GetMenuLanRect(ox, oy),
        // The way out stands last: under the door of an own world, above the account of a server. In an own world it
        // shares its row with the change of hero.
        SettingsMenuEntry.ChangeHero => GetMenuAccountRect(ox, oy),
        SettingsMenuEntry.ReturnToTitle => !isOwnWorld ? GetMenuReturnToTitleRect(ox, oy)
            : canChangeHero ? GetMenuSignOutRect(ox, oy)
            : GetMenuSaveAndQuitRect(ox, oy),
        SettingsMenuEntry.Account => GetMenuAccountRect(ox, oy),
        SettingsMenuEntry.SignOut or _ => GetMenuSignOutRect(ox, oy),
    };
}
