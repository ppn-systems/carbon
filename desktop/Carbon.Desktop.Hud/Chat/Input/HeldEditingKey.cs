// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;

namespace Carbon.Desktop.Hud.Chat.Input;

/// <summary>
/// The editing key that repeats while it is held: the one pressed last. The press itself arrives with the typed letters
/// (<see cref="Carbon.Graphics.Windowing.Abstractions.IInputState.EditingKeyTyped"/>).
/// </summary>
internal sealed class HeldEditingKey
{
    private static readonly EditingKey[] s_keys = Enum.GetValues<EditingKey>();

    private readonly KeyRepeat _repeat = new();
    private EditingKey? _key;

    /// <summary>Forgets the key, so one held from before nothing took text does not repeat into a field.</summary>
    public void Forget()
    {
        _key = null;
        _ = _repeat.Step(pressed: false, down: false, dt: 0f);
    }

    /// <summary>Gets the press the held key repeats this frame, if it does.</summary>
    public bool Step(in KeyboardSnapshot keyboard, float dt, out EditingKeyPress press)
    {
        bool pressed = false;
        foreach (EditingKey key in s_keys)
        {
            if (keyboard.IsKeyPressed((Key)key))
            {
                _key = key;
                pressed = true;
            }
        }

        if (_key is not { } held)
        {
            press = default;
            return false;
        }

        press = new EditingKeyPress(held, keyboard.IsKeyDown(Key.ControlLeft) || keyboard.IsKeyDown(Key.ControlRight));
        return _repeat.Step(pressed, keyboard.IsKeyDown((Key)held), dt);
    }
}
