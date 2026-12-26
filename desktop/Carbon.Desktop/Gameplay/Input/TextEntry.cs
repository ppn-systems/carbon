// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Windows;
using Carbon.Graphics.Windowing.Input;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>
/// Sends typed letters and editing keys, in the order they arrive, to the field of the window on top or
/// the chat line, or starts a chat command on <c>/</c>; a held editing key repeats here for all of them.
/// A window's field takes Backspace only. With nothing taking text the editing keys go to the focused control.
/// </summary>
internal sealed class TextEntry(IWorldSession session, HudUiState hudState, SettingsWindow settingsWindow, HudInput hudInput, UiSettings settings)
{
    private readonly HeldEditingKey _held = new();

    public void Receive(char ch)
    {
        if (settingsWindow.IsCapturingText)
        {
            settingsWindow.AccountForm.AppendChar(ch);
        }
        else if (hudInput.TextField is { } field)
        {
            _ = field.AppendChar(ch);
        }
        else if (hudState.Chat.InputLine.IsTyping)
        {
            _ = hudState.Chat.InputLine.Insert(ch);
        }
        // The typed '/' opens it too while the chat key is Slash, for layouts that put '/' on another key.
        else if (ch == '/' && settings.Keys.Bindings[GameAction.Chat] == KeyBindings.Default(GameAction.Chat) && !hudState.Windows.HasOpen && session.Death.View is null)
        {
            hudState.Chat.BeginCommandTyping();
        }
    }

    public void Press(EditingKeyPress press)
    {
        bool backspace = press.Key == EditingKey.Backspace;
        if (settingsWindow.IsCapturingText)
        {
            if (backspace)
            {
                settingsWindow.AccountForm.Backspace();
            }
        }
        else if (hudInput.TextField is { } field)
        {
            if (backspace)
            {
                _ = field.Backspace();
            }
        }
        else if (hudState.Chat.InputLine.IsTyping)
        {
            _ = hudState.Chat.InputLine.Press(press);
        }
        else
        {
            hudInput.PressFocused(press.Key);
        }
    }

    private bool TakesText => settingsWindow.IsCapturingText || hudInput.TextField is not null || hudState.Chat.InputLine.IsTyping;

    /// <summary>
    /// Once per frame: repeats a held editing key and blinks the caret. Only a key pressed while something takes text
    /// repeats: one held to walk does not move the caret of a line opened meanwhile.
    /// </summary>
    public void Step(in KeyboardSnapshot keyboard, float dt)
    {
        hudInput.TextField?.Step(dt);
        if (!this.TakesText)
        {
            _held.Forget();
        }
        else if (_held.Step(in keyboard, dt, out EditingKeyPress press))
        {
            this.Press(press);
        }
    }
}
