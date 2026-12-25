// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud;
using Carbon.Graphics.Windowing.Input;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>
/// Sends typed letters and editing keys, in the order they arrive, to the field of the window on top or
/// the chat line, or starts a chat command on <c>/</c>; a held Backspace repeats here for all of them.
/// Only Backspace edits: the other editing keys are not read.
/// </summary>
internal sealed class TextEntry(IWorldSession session, HudUiState hudState, HudInput hudInput, UiSettings settings)
{
    private readonly KeyRepeat _backspace = new();

    public void Receive(char ch)
    {
        if (hudState.IsAccountInputCapturingText)
        {
            hudState.AccountForm.AppendChar(ch);
        }
        else if (hudInput.TextField is { } field)
        {
            _ = field.AppendChar(ch);
        }
        else if (hudState.Chat.InputLine.IsTyping)
        {
            _ = hudState.Chat.InputLine.Append(ch);
        }
        // The typed '/' opens it too while the chat key is Slash, for layouts that put '/' on another key.
        else if (ch == '/' && settings.Keys[GameAction.Chat] == KeyBindings.Default(GameAction.Chat) && !hudState.HasActiveModal && session.LocalDeath is null)
        {
            hudState.Chat.BeginCommandTyping();
        }
    }

    public void Press(EditingKeyPress press)
    {
        if (press.Key != EditingKey.Backspace)
        {
            return;
        }

        if (hudState.IsAccountInputCapturingText)
        {
            hudState.AccountForm.Backspace();
        }
        else if (hudInput.TextField is { } field)
        {
            _ = field.Backspace();
        }
        else if (hudState.Chat.InputLine.IsTyping)
        {
            _ = hudState.Chat.InputLine.Backspace();
        }
    }

    /// <summary>Once per frame: repeats a held Backspace and blinks the caret.</summary>
    public void Step(bool backspacePressed, bool backspaceDown, float dt)
    {
        hudInput.TextField?.Step(dt);
        if (_backspace.Step(backspacePressed, backspaceDown, dt))
        {
            this.Press(new EditingKeyPress(EditingKey.Backspace));
        }
    }
}
