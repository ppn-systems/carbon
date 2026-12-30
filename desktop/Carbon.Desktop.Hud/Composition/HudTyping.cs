// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Input;
using Carbon.Desktop.Hud.Chat.Input;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Elements;
using Carbon.Graphics.Windowing.Input;

namespace Carbon.Desktop.Hud.Composition;

/// <summary>
/// Where typed letters and editing keys go, in the order they arrive: to the window on top while a field of it takes
/// text, else to the chat line. With neither, an editing key goes to the focused control and <c>/</c> opens the command
/// line. A held editing key repeats here for all of them.
/// </summary>
public sealed class HudTyping
{
    private readonly HudSurface _surface;
    private readonly HudWindowRegistry _windows;
    private readonly HudInput _input;
    private readonly HeldEditingKey _held = new();

    internal HudTyping(HudSurface surface, HudWindowRegistry windows, HudInput input)
    {
        _surface = surface;
        _windows = windows;
        _input = input;
    }

    private HudWindow? Writing => _surface.State.IsVisible && _windows.Current is { TakesText: true } window ? window : null;

    private bool TakesText => this.Writing is not null || _surface.State.Chat.InputLine.IsTyping;

    /// <summary>Gives a typed letter away; <paramref name="dead"/> keeps the command line shut on the death screen.</summary>
    public void TypeChar(char ch, bool dead)
    {
        HudUiState state = _surface.State;
        if (this.Writing is { } window)
        {
            window.TypeChar(ch);
        }
        else if (state.Chat.InputLine.IsTyping)
        {
            _ = state.Chat.InputLine.Insert(ch);
        }
        // The typed '/' opens it too while the chat key is Slash, for layouts that put '/' on another key.
        else if (ch == '/' && _surface.Settings.Keys.Bindings[GameAction.Chat] == KeyBindings.Default(GameAction.Chat) && !state.Windows.HasOpen && !dead)
        {
            state.Chat.BeginCommandTyping();
        }
    }

    /// <summary>Gives an editing key away.</summary>
    public void Press(EditingKeyPress press)
    {
        if (this.Writing is { } window)
        {
            window.PressTextKey(press);
        }
        else if (_surface.State.Chat.InputLine.IsTyping)
        {
            _ = _surface.State.Chat.InputLine.Press(press);
        }
        else
        {
            _input.PressFocused(press.Key);
        }
    }

    /// <summary>
    /// Once per frame: repeats a held editing key and blinks the caret. Only a key pressed while something takes text
    /// repeats: one held to walk does not move the caret of a line opened meanwhile.
    /// </summary>
    public void Step(in KeyboardSnapshot keyboard, float dt)
    {
        this.Writing?.StepText(dt);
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
