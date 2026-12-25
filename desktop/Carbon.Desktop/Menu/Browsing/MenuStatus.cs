// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Menu.Browsing;

/// <summary>The status line that follows something done on a menu list; empty clears it.</summary>
internal readonly record struct MenuStatus(string Message, bool IsError)
{
    /// <summary>Gets the line that clears the status.</summary>
    public static MenuStatus None { get; } = new(string.Empty, IsError: false);

    /// <summary>Says the words of <paramref name="key"/> as news.</summary>
    public static MenuStatus Told(string key) => new(GameText.Get(key), IsError: false);

    /// <summary>Says the words of <paramref name="key"/> as an error.</summary>
    public static MenuStatus Failed(string key) => new(GameText.Get(key), IsError: true);
}
