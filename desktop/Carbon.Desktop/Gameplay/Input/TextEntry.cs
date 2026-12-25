// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Windows;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>
/// Sends typed letters and Backspaces, in the order they arrive, to the field of the window on top, the map's pin name or
/// the chat line, or starts a chat command on <c>/</c>; a held Backspace repeats here for all of them.
/// </summary>
internal sealed class TextEntry(IWorldSession session, HudUiState hudState, HudInput hudInput, WorldMapWindow worldMapWindow, UiSettings settings)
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
        else if (hudState.IsWorldMapInputCapturingText)
        {
            _ = worldMapWindow.AppendWorldMapPinChar(ch);
        }
        else if (hudState.Chat.IsTyping)
        {
            _ = hudState.Chat.AppendChar(ch);
        }
        // The typed '/' opens it too while the chat key is Slash, for layouts that put '/' on another key.
        else if (ch == '/' && settings.Keys[GameAction.Chat] == KeyBindings.Default(GameAction.Chat) && !hudState.HasActiveModal && session.LocalDeath is null)
        {
            hudState.Chat.BeginCommandTyping();
        }
    }

    public void Backspace()
    {
        if (hudState.IsAccountInputCapturingText)
        {
            hudState.AccountForm.Backspace();
        }
        else if (hudInput.TextField is { } field)
        {
            _ = field.Backspace();
        }
        else if (hudState.IsWorldMapInputCapturingText)
        {
            _ = worldMapWindow.BackspaceWorldMapPinName();
        }
        else if (hudState.Chat.IsTyping)
        {
            _ = hudState.Chat.Backspace();
        }
    }

    /// <summary>Once per frame: repeats a held Backspace and blinks the caret.</summary>
    public void Step(bool backspacePressed, bool backspaceDown, float dt)
    {
        hudInput.TextField?.Step(dt);
        if (_backspace.Step(backspacePressed, backspaceDown, dt))
        {
            this.Backspace();
        }
    }
}
