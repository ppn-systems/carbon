// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;

namespace Carbon.Desktop.Scenes.Frame;

/// <summary>
/// What a menu screen is typed: characters, editing keys, the repeat of a held Backspace and the caps lock they show.
/// Bound while the screen is entered.
/// </summary>
internal sealed class MenuTypedInput(Action<char> typed, Action<EditingKeyPress> edited, Action erased)
{
    private readonly KeyRepeat _backspace = new();
    private IInputState? _bound;
    private bool _shiftDown;

    /// <summary>Gets the caps-lock state inferred from typed letters (password fields warn with it).</summary>
    public CapsLockTracker CapsLock { get; } = new();

    /// <summary>Takes what <paramref name="input"/> types from now on.</summary>
    public void Bind(IInputState input)
    {
        ArgumentNullException.ThrowIfNull(input);
        this.Release();
        _bound = input;
        input.CharacterReceived += this.Receive;
        input.EditingKeyTyped += edited;
    }

    /// <summary>Takes nothing any more.</summary>
    public void Release()
    {
        if (_bound is { } bound)
        {
            bound.CharacterReceived -= this.Receive;
            bound.EditingKeyTyped -= edited;
            _bound = null;
        }
    }

    /// <summary>Follows the held keys of one frame: Shift, caps lock and the repeat of Backspace.</summary>
    public void Advance(in KeyboardSnapshot keyboard, float dt)
    {
        _shiftDown = keyboard.IsKeyDown(Key.ShiftLeft) || keyboard.IsKeyDown(Key.ShiftRight);
        if (keyboard.IsKeyPressed(Key.CapsLock))
        {
            this.CapsLock.ObserveCapsLockKey();
        }

        // The press itself arrived with the typed letters; only the repeat of a held key is timed here.
        if (_backspace.Step(keyboard.IsKeyPressed(Key.Backspace), keyboard.IsKeyDown(Key.Backspace), dt))
        {
            erased();
        }
    }

    private void Receive(char ch)
    {
        this.CapsLock.ObserveCharacter(ch, _shiftDown);
        typed(ch);
    }
}
