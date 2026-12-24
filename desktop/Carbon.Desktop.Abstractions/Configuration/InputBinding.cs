// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Abstractions.Configuration;

/// <summary>
/// What triggers one action: a key, alone or with Shift, or one of the five mouse buttons, or nothing. A left and a
/// right modifier are the same binding, and a number-pad digit is the same binding as the digit above the letters.
/// </summary>
public readonly record struct InputBinding
{
    private const string NoneValue = "none";
    private const string MousePrefix = "mouse_";
    private const string ShiftPrefix = "shift_";

    private InputBinding(InputKey key, InputButton button, bool shift)
    {
        this.Key = key;
        this.Button = button;
        this.Shift = shift;
    }

    /// <summary>Gets the unbound binding.</summary>
    public static InputBinding None { get; } = new(InputKey.Unknown, InputButton.Unknown, shift: false);

    /// <summary>Gets the key, or <see cref="InputKey.Unknown"/>.</summary>
    public InputKey Key { get; }

    /// <summary>Gets the mouse button, or <see cref="InputButton.Unknown"/>.</summary>
    public InputButton Button { get; }

    /// <summary>Gets whether Shift is held with the key.</summary>
    public bool Shift { get; }

    /// <summary>Gets whether the action has a mouse button.</summary>
    public bool IsMouse => this.Button != InputButton.Unknown;

    /// <summary>Gets whether the action has neither a key nor a button.</summary>
    public bool IsNone => !this.IsMouse && this.Key == InputKey.Unknown;

    /// <summary>Returns a key binding; <see cref="None"/> for a key that stays fixed (<see cref="IsReserved"/>).</summary>
    public static InputBinding Of(InputKey key, bool shift = false)
    {
        key = Normalize(key);
        if (key == InputKey.Unknown || IsReserved(key))
        {
            return None;
        }

        // Shift with a modifier is not a binding of its own.
        return new InputBinding(key, InputButton.Unknown, shift && !IsModifier(key));
    }

    /// <summary>Returns a mouse binding; <see cref="None"/> for any button past the fifth.</summary>
    public static InputBinding Of(InputButton button) =>
        button is InputButton.Left or InputButton.Right or InputButton.Middle or InputButton.Button4 or InputButton.Button5
            ? new InputBinding(InputKey.Unknown, button, shift: false)
            : None;

    /// <summary>Returns the one key that stands for both of a pair: left modifier, or digit for a number-pad digit.</summary>
    public static InputKey Normalize(InputKey key)
    {
        if (key == InputKey.ShiftRight)
        {
            return InputKey.ShiftLeft;
        }

        if (key == InputKey.ControlRight)
        {
            return InputKey.ControlLeft;
        }

        if (key == InputKey.AltRight)
        {
            return InputKey.AltLeft;
        }

        return key is >= InputKey.Keypad0 and <= InputKey.Keypad9 ? InputKey.Number0 + (key - InputKey.Keypad0) : key;
    }

    /// <summary>Returns whether <paramref name="key"/> has a fixed job and cannot be bound.</summary>
    public static bool IsReserved(InputKey key) => key is InputKey.Escape or InputKey.Delete or InputKey.Enter or InputKey.KeypadEnter or InputKey.Backspace
        or InputKey.Up or InputKey.Down or InputKey.Left or InputKey.Right or InputKey.F3
        or InputKey.Minus or InputKey.Equal or InputKey.KeypadSubtract or InputKey.KeypadAdd or InputKey.PageUp or InputKey.PageDown;

    /// <summary>Returns whether <paramref name="key"/> is Shift, Ctrl or Alt.</summary>
    public static bool IsModifier(InputKey key) => Normalize(key) is InputKey.ShiftLeft or InputKey.ControlLeft or InputKey.AltLeft;

    /// <summary>Returns the <c>settings.ini</c> value, e.g. <c>shift_number1</c>, <c>mouse_left</c> or <c>none</c>.</summary>
    public string ToSetting()
    {
        if (this.IsNone)
        {
            return NoneValue;
        }

        string value = this.IsMouse ? MousePrefix + this.Button : (this.Shift ? ShiftPrefix : string.Empty) + this.Key;
        return value.ToLowerInvariant();
    }

    /// <summary>Reads a <c>settings.ini</c> value written by <see cref="ToSetting"/>.</summary>
    /// <returns><see langword="false"/> for anything else, a fixed key included.</returns>
    public static bool TryParse(string value, out InputBinding binding)
    {
        ArgumentNullException.ThrowIfNull(value);
        binding = None;
        string text = value.Trim();
        if (text.Equals(NoneValue, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (text.StartsWith(MousePrefix, StringComparison.OrdinalIgnoreCase))
        {
            binding = TryParseName(text[MousePrefix.Length..], out InputButton button) ? Of(button) : None;
            return !binding.IsNone;
        }

        bool shift = text.StartsWith(ShiftPrefix, StringComparison.OrdinalIgnoreCase);
        binding = TryParseName(shift ? text[ShiftPrefix.Length..] : text, out InputKey key) ? Of(key, shift) : None;
        return !binding.IsNone;
    }

    // Enum.TryParse also reads bare numbers, which are not names.
    private static bool TryParseName<TEnum>(string name, out TEnum value)
        where TEnum : struct, Enum
    {
        value = default;
        return name.Length > 0 && char.IsAsciiLetter(name[0]) && Enum.TryParse(name, ignoreCase: true, out value) && Enum.IsDefined(value);
    }
}
