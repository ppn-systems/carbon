// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Settings;

/// <summary>The question shown the first time Allow Cheats is switched on in a local world (ADR-065).</summary>
internal sealed class LocalCheatsConfirmDialog
{
    private readonly UiConfirmDialog _dialog = new();
    private double _epoch = double.NaN;

    /// <summary>Gets whether the question stands.</summary>
    internal bool IsOpen { get; private set; }

    /// <summary>Asks the question.</summary>
    internal void Open() => this.IsOpen = true;

    /// <summary>Drops the question without enabling cheats.</summary>
    internal void Dismiss() => this.IsOpen = false;

    /// <summary>Takes a left click while open: Continue commits, Cancel or a click outside drops the question.</summary>
    internal SettingsModalAction HandleClick(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        UiDialogLayout layout = UiDialogLayout.For(viewportWidth, viewportHeight, hasCell: false, hasStepper: false);
        UiDialogPart part = layout.HitTest(mousePos);
        this.IsOpen = part == UiDialogPart.Body;
        return part == UiDialogPart.Confirm ? SettingsModalAction.ToggleLocalCheats : SettingsModalAction.SettingChanged;
    }

    /// <summary>Draws the question over the page, with the dialog's own entry and exit, in a begun sprite batch.</summary>
    internal void Draw(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        BitmapFont font,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse,
        double seconds,
        bool reduceMotion)
    {
        if (!this.IsOpen && !_dialog.IsVisible)
        {
            return;
        }

        // Counted from the first frame, so that the float time of the animation keeps its precision.
        _epoch = double.IsNaN(_epoch) ? seconds : _epoch;
        UiDialogContent content = new(
            GameText.Get("settings.cheats_confirm_title"),
            string.Empty,
            UiPalette.TextPrimary,
            GameText.Get("settings.cheats_confirm_body"),
            GameText.Get("settings.cheats_confirm_accept"),
            GameText.Get("settings.cheats_confirm_cancel"),
            UiButtonKind.Primary);
        _dialog.Update(this.IsOpen, in content, (float)(seconds - _epoch), reduceMotion);
        if (!_dialog.IsVisible)
        {
            return;
        }

        _dialog.Draw(spriteBatch, skin, viewportWidth, viewportHeight, mouse, pointerDown: false);
        _dialog.DrawText(spriteBatch, font, viewportWidth, viewportHeight, mouse, pointerDown: false);
    }
}
