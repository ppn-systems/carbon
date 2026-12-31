// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Settings;

/// <summary>A question a page of the settings window puts before something is done.</summary>
/// <param name="keys">The localization keys of the question and its two answers.</param>
/// <param name="accepted">What a click on the first answer asks of the game.</param>
internal sealed class SettingsConfirmDialog(SettingsQuestionKeys keys, SettingsModalAction accepted)
{
    private readonly UiConfirmDialog _dialog = new();
    private double _epoch = double.NaN;

    /// <summary>Gets whether the question stands.</summary>
    internal bool IsOpen { get; private set; }

    /// <summary>Asks the question.</summary>
    internal void Open() => this.IsOpen = true;

    /// <summary>Drops the question unanswered.</summary>
    internal void Dismiss() => this.IsOpen = false;

    /// <summary>Takes a left click while open: the first answer commits, Cancel or a click outside drops the question.</summary>
    internal SettingsModalAction HandleClick(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        UiDialogLayout layout = UiDialogLayout.For(viewportWidth, viewportHeight, hasCell: false, hasStepper: false);
        UiDialogPart part = layout.HitTest(mousePos);
        this.IsOpen = part == UiDialogPart.Body;
        return part == UiDialogPart.Confirm ? accepted : SettingsModalAction.SettingChanged;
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
            GameText.Get(keys.Title),
            string.Empty,
            UiPalette.TextPrimary,
            GameText.Get(keys.Body),
            GameText.Get(keys.Accept),
            GameText.Get(keys.Cancel),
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
