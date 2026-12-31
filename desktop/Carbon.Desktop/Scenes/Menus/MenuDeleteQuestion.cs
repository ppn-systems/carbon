// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Menu;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;

namespace Carbon.Desktop.Scenes.Menus;

/// <summary>
/// The question a menu list asks before it deletes, in the shared <see cref="UiConfirmDialog"/>: the keys and the pointer
/// that answer it. Cancel has the focus when it opens, and a click beside the buttons answers nothing.
/// </summary>
internal sealed class MenuDeleteQuestion
{
    private const float FocusWidth = 2f;

    private readonly UiConfirmDialog _dialog = new();
    private UiDialogContent _content;
    private bool _confirmFocused;
    private Vector2 _pointer;
    private bool _pointerDown;

    /// <summary>Gets whether the question is waiting for an answer.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>Gets where the button that deletes is.</summary>
    public RectangleF ConfirmBounds(int width, int height) => _dialog.Layout(width, height).Confirm;

    /// <summary>Asks <paramref name="body"/>, with <paramref name="title"/> and the word on the button that deletes.</summary>
    public void Open(string title, string body, string confirmLabel, string cancelLabel)
    {
        _content = new UiDialogContent(title, string.Empty, default, body, confirmLabel, cancelLabel, UiButtonKind.Danger);
        _confirmFocused = false;
        this.IsOpen = true;
    }

    /// <summary>Takes one frame of input while the question is open, and always advances the dialog.</summary>
    public MenuFormAction Update(
        KeyboardSnapshot kb, Vector2 pointer, bool leftDown, bool leftPressed, int width, int height, float time, bool reduceMotion, IUiSoundSink? sounds)
    {
        _pointer = pointer;
        _pointerDown = leftDown;
        MenuFormAction answer = MenuFormAction.None;
        if (this.IsOpen)
        {
            if (kb.IsKeyPressed(Key.Tab) || kb.IsKeyPressed(Key.Left) || kb.IsKeyPressed(Key.Right))
            {
                _confirmFocused = !_confirmFocused;
            }

            UiDialogPart clicked = leftPressed ? _dialog.Layout(width, height).HitTest(pointer) : UiDialogPart.Outside;
            bool activate = kb.IsKeyPressed(Key.Enter) || kb.IsKeyPressed(Key.KeypadEnter) || kb.IsKeyPressed(Key.Space);
            if (kb.IsKeyPressed(Key.Escape) || clicked == UiDialogPart.Cancel || (activate && !_confirmFocused))
            {
                answer = MenuFormAction.Cancel;
            }
            else if (clicked == UiDialogPart.Confirm || activate)
            {
                answer = MenuFormAction.Submit;
            }

            if (answer != MenuFormAction.None)
            {
                sounds?.Click();
                this.IsOpen = false;
            }
        }

        _dialog.Update(this.IsOpen, in _content, time, reduceMotion);
        return answer;
    }

    /// <summary>Draws the dialog over everything, in a sprite pass after the screen's texts.</summary>
    public void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(skin);
        if (!_dialog.IsVisible)
        {
            return;
        }

        _dialog.Draw(spriteBatch, skin, width, height, _pointer, _pointerDown);
        _dialog.DrawText(spriteBatch, font, width, height, _pointer, _pointerDown);
        if (this.IsOpen)
        {
            UiDialogLayout layout = _dialog.Layout(width, height);
            RectangleF focused = _confirmFocused ? layout.Confirm : layout.Cancel;
            RectangleF ring = new(focused.X - 3f, focused.Y - 3f, focused.Width + 6f, focused.Height + 6f);
            skin.DrawRing(spriteBatch, in ring, FocusWidth, MenuPalette.FocusRing);
        }
    }
}
