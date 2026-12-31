// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Input;
using Carbon.Desktop.Hud.Settings.Pages;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Settings;

/// <summary>
/// Layout of the Pause/Options window (<see cref="SettingsModalWidget"/>): the panel size of each page, the menu buttons,
/// the option grid and the Done button. Pure geometry shared by drawing and hit-testing; extracted from the widget with
/// values unchanged.
/// </summary>
internal static class SettingsModalLayout
{
    internal const float MenuPanelW = 460f;
    internal const float MenuPanelH = 378f;
    internal const float OptionsPanelW = 660f;
    internal const float AudioPanelH = 310f;
    internal const float DisplayPanelH = 500f;
    internal const float DisplaySingleplayerPanelH = 540f;
    internal const float ControlsPanelW = 880f;
    internal const float ControlsPanelH = 548f;
    internal const float ModsPanelW = 880f;
    internal const float ModsPanelH = 510f;
    internal const float ControlsFirstRowY = 92f;
    internal const float ControlsRowStep = 24f;
    internal const float ControlsCardHeight = 438f;
    internal const float OptionRowHeight = 36f;
    internal const float AccountPanelH = 474f;
    internal const float AccountFieldWidth = 400f;
    internal const float AccountFieldTop = 72f;
    internal const float AccountFieldStep = 76f;

    private const float OptionRowPitch = 40f;

    // The Options page holds eleven lines in a single player world, so its lines stand a unit closer.
    private const float DisplayRowPitch = 39f;

    // Alone on its line, so it takes the whole of it and no cell stands empty above a world's own rows.
    private const int LastPreferenceRow = 18;
    private const float OptionColumnWidth = (OptionsPanelW - (2f * UiMetrics.WindowInset) - UiMetrics.WindowCardGap) / 2f;

    /// <summary>Gets the panel origin and size of <paramref name="page"/>, centred in the viewport.</summary>
    internal static (float Ox, float Oy, float Width, float Height) Frame(SettingsPage page, int viewportWidth, int viewportHeight, bool isOwnWorld = false)
    {
        (float w, float h) = page switch
        {
            SettingsPage.Options => (OptionsPanelW, isOwnWorld ? DisplaySingleplayerPanelH : DisplayPanelH),
            SettingsPage.Audio => (OptionsPanelW, AudioPanelH),
            SettingsPage.Account => (OptionsPanelW, AccountPanelH),
            SettingsPage.Controls => (ControlsPanelW, ControlsPanelH),
            SettingsPage.Mods => (ModsPanelW, ModsPanelH),
            SettingsPage.Lan => (SettingsLanLayout.Width, SettingsLanLayout.Height),
            SettingsPage.Menu or _ => (MenuPanelW, MenuPanelH),
        };
        (float ox, float oy) = OriginFor(w, h, viewportWidth, viewportHeight);
        return (ox, oy, w, h);
    }

    /// <summary>Gets the first action of Controls column <paramref name="column"/> (<c>0..3</c>).</summary>
    internal static GameAction FirstInColumn(int column) => column switch
    {
        0 => GameAction.MoveUp,
        1 => GameAction.Inventory,
        2 => GameAction.Hotbar1,
        _ => GameAction.Skill1,
    };

    /// <summary>Gets the row of <paramref name="action"/>, keycap and name: what a click starts rebinding.</summary>
    internal static RectangleF GetControlRowRect(float ox, float oy, GameAction action)
    {
        int column = action >= GameAction.Skill1 ? 3 : action >= GameAction.Hotbar1 ? 2 : action >= GameAction.Inventory ? 1 : 0;
        float x = ox + 28f + (column < 2 ? column * 244f : 488f + ((column - 2) * 172f));
        float width = column < 2 ? 236f : 164f;
        return new RectangleF(x, oy + ControlsFirstRowY + ((action - FirstInColumn(column)) * ControlsRowStep), width, 22f);
    }

    /// <summary>Gets the keycap of <paramref name="action"/> on its row.</summary>
    internal static RectangleF GetControlCapRect(float ox, float oy, GameAction action)
    {
        RectangleF row = GetControlRowRect(ox, oy, action);
        return new RectangleF(row.X + 4f, row.Y + 3f, row.Width > 200f ? 64f : 52f, UiKeyCap.Height);
    }

    /// <summary>Gets the Reset to defaults button of the Controls page.</summary>
    internal static RectangleF GetControlsResetRect(float ox, float oy) => new(ox + UiMetrics.WindowInset, oy + 492f, 250f, 40f);

    /// <summary>Gets the row of a volume slider or an audio switch on the Audio page, row <c>0..4</c>, column <c>0..1</c>.</summary>
    internal static RectangleF GetOptionButtonRect(float ox, float oy, int row, int col) => OptionRect(ox, oy, (row * 2) + col, OptionRowPitch);

    /// <summary>
    /// Gets the row of option <paramref name="index"/> on the Options page, in two columns; the whole panel fits the
    /// smallest remembered window (960 × 540).
    /// </summary>
    internal static RectangleF GetDisplayOptionRect(float ox, float oy, int index)
    {
        RectangleF cell = OptionRect(ox, oy, index, DisplayRowPitch);
        return index == LastPreferenceRow ? new RectangleF(cell.X, cell.Y, OptionsPanelW - (2f * UiMetrics.WindowInset), cell.Height) : cell;
    }

    /// <summary>Gets the singleplayer-only Allow Cheats row on the bottom-left of the Options grid.</summary>
    internal static RectangleF GetLocalCheatsButtonRect(float ox, float oy) =>
        GetDisplayOptionRect(ox, oy, 20);

    /// <summary>Gets the singleplayer-only Game Mode row on the bottom-right of the Options grid (ADR-078).</summary>
    internal static RectangleF GetLocalGameModeButtonRect(float ox, float oy) =>
        GetDisplayOptionRect(ox, oy, 21);

    private static RectangleF OptionRect(float ox, float oy, int index, float pitch) => new(
        ox + UiMetrics.WindowInset + (index % 2 * (OptionColumnWidth + UiMetrics.WindowCardGap)),
        oy + UiMetrics.WindowContentTop + (index / 2 * pitch),
        OptionColumnWidth,
        OptionRowHeight);

    internal static (float Ox, float Oy) OriginFor(float w, float h, int viewportWidth, int viewportHeight) =>
        (MathF.Floor((viewportWidth - w) * 0.5f), MathF.Floor((viewportHeight - h) * 0.5f));

    internal static RectangleF GetMenuBackToGameRect(float ox, float oy) => new(ox + 10f, oy + 56f, 440f, 42f);

    internal static RectangleF GetMenuOptionsRect(float ox, float oy) => new(ox + 10f, oy + 110f, 214f, 40f);

    internal static RectangleF GetMenuAudioRect(float ox, float oy) => new(ox + 236f, oy + 110f, 214f, 40f);

    internal static RectangleF GetMenuControlsRect(float ox, float oy) => new(ox + 10f, oy + 162f, 214f, 40f);

    internal static RectangleF GetMenuLanguageRect(float ox, float oy) => new(ox + 236f, oy + 162f, 214f, 40f);

    /// <summary>Gets the Mods button; during a run it gives up its right half to <see cref="GetMenuLeaveRunRect"/>.</summary>
    internal static RectangleF GetMenuModsRect(float ox, float oy, bool inRun = false) => new(ox + 10f, oy + 214f, inRun ? 214f : 440f, 40f);

    internal static RectangleF GetMenuLeaveRunRect(float ox, float oy) => new(ox + 236f, oy + 214f, 214f, 40f);

    internal static RectangleF GetMenuReturnToTitleRect(float ox, float oy) => new(ox + 10f, oy + 268f, 440f, 42f);

    /// <summary>Gets the button of the door to the local network, which only the menu of an own world has.</summary>
    internal static RectangleF GetMenuLanRect(float ox, float oy) => new(ox + 10f, oy + 268f, 440f, 42f);

    /// <summary>Gets the Save and Quit button of an own world, under <see cref="GetMenuLanRect"/>.</summary>
    internal static RectangleF GetMenuSaveAndQuitRect(float ox, float oy) => new(ox + 10f, oy + 320f, 440f, 42f);

    /// <summary>Gets the Account button, which only a server's menu has.</summary>
    internal static RectangleF GetMenuAccountRect(float ox, float oy) => new(ox + 10f, oy + 320f, 214f, 42f);

    /// <summary>Gets the Sign out button, which only a server's menu has.</summary>
    internal static RectangleF GetMenuSignOutRect(float ox, float oy) => new(ox + 236f, oy + 320f, 214f, 42f);

    /// <summary>Gets the Account page field <paramref name="index"/>: current, new, then the new one again.</summary>
    internal static RectangleF GetAccountFieldRect(float ox, float oy, int index) =>
        new(ox + ((OptionsPanelW - AccountFieldWidth) * 0.5f), oy + AccountFieldTop + (index * AccountFieldStep), AccountFieldWidth, 40f);

    /// <summary>Gets the change button, in the column of the fields.</summary>
    internal static RectangleF GetAccountChangeRect(float ox, float oy) =>
        new(ox + ((OptionsPanelW - AccountFieldWidth) * 0.5f), oy + 282f, AccountFieldWidth, 40f);

    /// <summary>Gets the button that signs other devices out, under the change button.</summary>
    internal static RectangleF GetAccountSignOutOthersRect(float ox, float oy) =>
        new(ox + ((OptionsPanelW - AccountFieldWidth) * 0.5f), oy + 330f, AccountFieldWidth, 40f);

    /// <summary>Gets the line under the sign-out button: its hint, or what came of a request.</summary>
    internal static RectangleF GetAccountStatusRect(float ox, float oy) => new(ox + 10f, oy + 374f, OptionsPanelW - 20f, 28f);

    internal static RectangleF GetDoneButtonRect(float ox, float oy, float panelW, SettingsPage page, bool isOwnWorld = false)
    {
        // Done shares its line with the button that closes the door.
        if (page == SettingsPage.Lan)
        {
            return SettingsLanLayout.Done(ox, oy);
        }

        float y = page switch
        {
            SettingsPage.Controls => oy + 492f,
            SettingsPage.Mods => oy + 456f,
            SettingsPage.Options when isOwnWorld => oy + DisplaySingleplayerPanelH - 56f,
            SettingsPage.Options => oy + DisplayPanelH - 56f,
            SettingsPage.Audio => oy + AudioPanelH - 56f,
            SettingsPage.Account => oy + 418f,
            SettingsPage.Lan or SettingsPage.Menu or _ => oy + 356f,
        };
        return new(ox + MathF.Floor((panelW - 260f) * 0.5f), y, 260f, 40f);
    }

    internal static RectangleF GetCheatsConfirmDialogRect(int viewportWidth, int viewportHeight) =>
        UiDialogLayout.For(viewportWidth, viewportHeight, hasCell: false, hasStepper: false).Box;

    internal static RectangleF GetCheatsConfirmAcceptRect(in RectangleF dialog) =>
        new UiDialogLayout(dialog, HasCell: false, HasStepper: false).Confirm;

    internal static RectangleF GetCheatsConfirmCancelRect(in RectangleF dialog) =>
        new UiDialogLayout(dialog, HasCell: false, HasStepper: false).Cancel;
}
