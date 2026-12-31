// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Desktop.Abstractions.Configuration.Input;

namespace Carbon.Desktop.Abstractions.Localization;

/// <summary>How a binding is written for the player.</summary>
public static class KeyNames
{
    private static readonly string[] s_mouseKeys =
    [
        "settings.mouse.left", "settings.mouse.right", "settings.mouse.middle", "settings.mouse.button4", "settings.mouse.button5",
    ];

    private static readonly FrozenDictionary<InputKey, string> s_symbols = new Dictionary<InputKey, string>
    {
        [InputKey.ShiftLeft] = "Shift",
        [InputKey.ControlLeft] = "Ctrl",
        [InputKey.AltLeft] = "Alt",
        [InputKey.Slash] = "/",
        [InputKey.BackSlash] = "\\",
        [InputKey.Comma] = ",",
        [InputKey.Period] = ".",
        [InputKey.Semicolon] = ";",
        [InputKey.Apostrophe] = "'",
        [InputKey.LeftBracket] = "[",
        [InputKey.RightBracket] = "]",
        [InputKey.GraveAccent] = "`",
    }.ToFrozenDictionary();

    /// <summary>Returns the name of <paramref name="binding"/>; mouse buttons and "not set" are localized.</summary>
    /// <param name="binding">The binding.</param>
    /// <param name="text">The text of a locale key in the language to name it in.</param>
    public static string Of(InputBinding binding, Func<string, string> text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (binding.IsNone)
        {
            return text("settings.key.unbound");
        }

        if (binding.IsMouse)
        {
            return text(s_mouseKeys[MouseNumber(binding.Button) - 1]);
        }

        return (binding.Ctrl ? "Ctrl+" : string.Empty) + KeyName(binding.Key);
    }

    /// <summary>Returns the short name a slot corner has room for, e.g. <c>C+1</c>; empty when unbound.</summary>
    public static string Compact(InputBinding binding)
    {
        if (binding.IsNone)
        {
            return string.Empty;
        }

        return binding.IsMouse
            ? "M" + MouseNumber(binding.Button).ToString(CultureInfo.InvariantCulture)
            : (binding.Ctrl ? "C+" : string.Empty) + KeyName(binding.Key);
    }

    // 1 to 5: left, right, middle and the two side buttons.
    private static int MouseNumber(InputButton button)
    {
        if (button == InputButton.Left)
        {
            return 1;
        }

        if (button == InputButton.Right)
        {
            return 2;
        }

        return button == InputButton.Middle ? 3 : button == InputButton.Button4 ? 4 : 5;
    }

    private static string KeyName(InputKey key)
    {
        if (key is >= InputKey.Number0 and <= InputKey.Number9)
        {
            return ((char)('0' + (key - InputKey.Number0))).ToString();
        }

        return s_symbols.TryGetValue(key, out string? symbol) ? symbol : key.ToString();
    }
}
