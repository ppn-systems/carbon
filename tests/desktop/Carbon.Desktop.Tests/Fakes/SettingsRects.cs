// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Settings;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>Where the buttons of the settings window stand in a viewport.</summary>
internal static class SettingsRects
{
    public static RectangleF MenuBackToGame(int width, int height) => Menu(SettingsMenuEntry.BackToGame, width, height);

    public static RectangleF MenuOptions(int width, int height) => Menu(SettingsMenuEntry.Options, width, height);

    public static RectangleF MenuAudio(int width, int height) => Menu(SettingsMenuEntry.Audio, width, height);

    public static RectangleF MenuControls(int width, int height) => Menu(SettingsMenuEntry.Controls, width, height);

    public static RectangleF MenuLanguage(int width, int height) => Menu(SettingsMenuEntry.Language, width, height);

    public static RectangleF MenuMods(int width, int height) => Menu(SettingsMenuEntry.Mods, width, height);

    public static RectangleF MenuReturnToTitle(int width, int height) => Menu(SettingsMenuEntry.ReturnToTitle, width, height);

    public static RectangleF MenuAccount(int width, int height) => Menu(SettingsMenuEntry.Account, width, height);

    public static RectangleF MenuSignOut(int width, int height) => Menu(SettingsMenuEntry.SignOut, width, height);

    public static RectangleF AudioRow(int width, int height, int index)
    {
        (float ox, float oy, _, _) = SettingsModalLayout.Frame(SettingsPage.Audio, width, height);
        return SettingsModalLayout.GetOptionButtonRect(ox, oy, index / 2, index % 2);
    }

    public static RectangleF Done(int width, int height, SettingsPage page, bool isSingleplayer = false)
    {
        (float ox, float oy, float panel, _) = SettingsModalLayout.Frame(page, width, height, isSingleplayer);
        return SettingsModalLayout.GetDoneButtonRect(ox, oy, panel, page, isSingleplayer);
    }

    public static RectangleF LocalCheats(int width, int height)
    {
        (float ox, float oy, _, _) = SettingsModalLayout.Frame(SettingsPage.Options, width, height, isSingleplayer: true);
        return SettingsModalLayout.GetLocalCheatsButtonRect(ox, oy);
    }

    public static RectangleF CheatsAccept(int width, int height)
    {
        RectangleF dialog = SettingsModalLayout.GetCheatsConfirmDialogRect(width, height);
        return SettingsModalLayout.GetCheatsConfirmAcceptRect(in dialog);
    }

    public static RectangleF CheatsCancel(int width, int height)
    {
        RectangleF dialog = SettingsModalLayout.GetCheatsConfirmDialogRect(width, height);
        return SettingsModalLayout.GetCheatsConfirmCancelRect(in dialog);
    }

    // The menu of a server, outside a run.
    private static RectangleF Menu(SettingsMenuEntry entry, int width, int height)
    {
        (float ox, float oy, _, _) = SettingsModalLayout.Frame(SettingsPage.Menu, width, height);
        return SettingsMenuLayout.Rect(entry, ox, oy, inRun: false);
    }
}
