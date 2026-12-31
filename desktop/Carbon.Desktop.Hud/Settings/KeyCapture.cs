// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Input;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;

namespace Carbon.Desktop.Hud.Settings;

/// <summary>
/// The Controls page waiting for the key of one action: the next key or mouse button is bound, Escape cancels and Delete
/// clears. A modifier is bound when it is let go without another key, so Ctrl+key can still be pressed.
/// </summary>
internal sealed class KeyCapture
{
    private static readonly Key[] s_keys = Enum.GetValues<Key>();

    private Key _modifier = Key.Unknown;

    /// <summary>Gets the action waiting for a key, or <see langword="null"/>.</summary>
    public GameAction? Action { get; private set; }

    /// <summary>Gets the action rebound last, while it and <see cref="Swapped"/> are shown as swapped.</summary>
    public GameAction Rebound { get; private set; }

    /// <summary>Gets the action that took the old key of <see cref="Rebound"/>, or <see langword="null"/>.</summary>
    public GameAction? Swapped { get; private set; }

    /// <summary>Starts waiting for the key of <paramref name="action"/>.</summary>
    public void Begin(GameAction action)
    {
        this.Cancel();
        this.Action = action;
    }

    /// <summary>Stops waiting and forgets the last swap.</summary>
    public void Cancel()
    {
        this.Action = null;
        this.Swapped = null;
        _modifier = Key.Unknown;
    }

    /// <summary>Reads one frame of input while <see cref="Action"/> waits.</summary>
    /// <returns><see langword="true"/> when <paramref name="keys"/> changed.</returns>
    public bool Update(in KeyboardSnapshot keyboard, in MouseSnapshot mouse, KeyBindings keys)
    {
        if (this.Action is not { } action)
        {
            return false;
        }

        if (keyboard.IsKeyPressed(Key.Escape))
        {
            this.Cancel();
            return false;
        }

        if (keyboard.IsKeyPressed(Key.Delete))
        {
            return this.Bind(action, InputBinding.None, keys);
        }

        for (MouseButton button = MouseButton.Left; button <= MouseButton.Button5; button++)
        {
            if (mouse.IsButtonPressed(button) && KeyBindings.CanBind(action, InputBinding.Of((InputButton)button)))
            {
                return this.Bind(action, InputBinding.Of((InputButton)button), keys);
            }
        }

        bool ctrl = keyboard.IsKeyDown(Key.ControlLeft) || keyboard.IsKeyDown(Key.ControlRight);
        for (int i = 0; i < s_keys.Length; i++)
        {
            Key key = s_keys[i];
            if (key == Key.Unknown || !keyboard.IsKeyPressed(key))
            {
                continue;
            }

            if (InputBinding.IsModifier((InputKey)key))
            {
                _modifier = key;
                continue;
            }

            // A fixed key, or one this action cannot take (KeyBindings.CanBind), is ignored: the page keeps waiting.
            InputBinding binding = InputBinding.Of((InputKey)key, ctrl);
            if (!binding.IsNone && KeyBindings.CanBind(action, binding))
            {
                return this.Bind(action, binding, keys);
            }
        }

        return _modifier != Key.Unknown && !keyboard.IsKeyDown(_modifier) && KeyBindings.CanBind(action, InputBinding.Of((InputKey)_modifier)) && this.Bind(action, InputBinding.Of((InputKey)_modifier), keys);
    }

    private bool Bind(GameAction action, InputBinding binding, KeyBindings keys)
    {
        bool changed = keys[action] != binding;
        this.Cancel();
        this.Rebound = action;
        this.Swapped = keys.Assign(action, binding);
        return changed;
    }
}
