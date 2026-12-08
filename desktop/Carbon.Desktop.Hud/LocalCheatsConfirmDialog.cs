// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Desktop.Hud.Settings;
using static Carbon.Desktop.Hud.Settings.SettingsModalLayout;

namespace Carbon.Desktop.Hud;

/// <summary>
/// Minecraft-style confirmation popup shown the first time Allow Cheats is activated in a local world (ADR-065).
/// </summary>
internal sealed class LocalCheatsConfirmDialog
{
    /// <summary>Gets whether the confirmation popup is currently visible.</summary>
    internal bool IsOpen { get; private set; }

    /// <summary>Opens the confirmation dialog.</summary>
    internal void Open() => this.IsOpen = true;

    /// <summary>Dismisses the confirmation dialog without enabling cheats.</summary>
    internal void Dismiss() => this.IsOpen = false;

    /// <summary>Processes a left click while visible, dismissing the popup and committing if Continue was clicked.</summary>
    internal SettingsModalAction HandleClick(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        RectangleF dialog = GetCheatsConfirmDialogRect(viewportWidth, viewportHeight);
        this.IsOpen = false;
        return GetCheatsConfirmAcceptRect(in dialog).Contains(mousePos)
            ? SettingsModalAction.ToggleLocalCheats
            : SettingsModalAction.SettingChanged;
    }

    /// <summary>Draws the dialog card and Accept/Cancel button chrome.</summary>
    internal static void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos)
    {
        RectangleF dialog = GetCheatsConfirmDialogRect(viewportWidth, viewportHeight);
        skin.DrawCard(spriteBatch, in dialog, UiPalette.BorderActive);

        RectangleF acceptBtn = GetCheatsConfirmAcceptRect(in dialog);
        bool acceptHover = mouseScreenPos.HasValue && acceptBtn.Contains(mouseScreenPos.Value);
        skin.DrawButton(
            spriteBatch,
            in acceptBtn,
            acceptHover ? UiPalette.ConfirmHoverFill : UiPalette.ConfirmFill,
            UiPalette.ConfirmBorder);

        RectangleF cancelBtn = GetCheatsConfirmCancelRect(in dialog);
        bool cancelHover = mouseScreenPos.HasValue && cancelBtn.Contains(mouseScreenPos.Value);
        skin.DrawButton(
            spriteBatch,
            in cancelBtn,
            cancelHover ? UiPalette.SlotHoverFill : UiPalette.CardFill,
            cancelHover ? UiPalette.BorderActive : UiPalette.BorderOuter);
    }

    /// <summary>Draws the localized title, warning body, and Accept/Cancel labels.</summary>
    internal static void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        int viewportWidth,
        int viewportHeight)
    {
        ColorRgba black = UiPalette.TextOutline;
        RectangleF dialog = GetCheatsConfirmDialogRect(viewportWidth, viewportHeight);
        RectangleF titleBand = new(dialog.X + 16f, dialog.Y + 12f, dialog.Width - 32f, 32f);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("settings.cheats_confirm_title"), in titleBand, UiPalette.TextWarm, black, 1.15f);

        TextLayoutOptions wrap = new(dialog.Width - 44f, wordWrap: true);
        spriteBatch.DrawOutlinedString(
            font,
            GameText.Get("settings.cheats_confirm_body"),
            new Vector2(dialog.X + 22f, dialog.Y + 56f),
            in wrap,
            UiPalette.TextPrimary,
            black,
            1,
            0.95f);

        RectangleF acceptRect = GetCheatsConfirmAcceptRect(in dialog);
        NineSliceUiSkin.DrawCenteredTruncatedText(spriteBatch, font, GameText.Get("settings.cheats_confirm_accept"), in acceptRect, acceptRect.Width - 16f, UiPalette.TextPrimary, black, 1f);
        RectangleF cancelRect = GetCheatsConfirmCancelRect(in dialog);
        NineSliceUiSkin.DrawCenteredTruncatedText(spriteBatch, font, GameText.Get("settings.cheats_confirm_cancel"), in cancelRect, cancelRect.Width - 16f, UiPalette.TextPrimary, black, 1f);
    }
}
