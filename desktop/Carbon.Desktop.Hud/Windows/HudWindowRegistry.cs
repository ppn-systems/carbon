// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Hud;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The HUD's windows, one per <see cref="HudModalKind"/>.</summary>
internal sealed class HudWindowRegistry
{
    private readonly HudWindow?[] _windows = new HudWindow?[Enum.GetValues<HudModalKind>().Length];

    /// <summary>Gets the window of <paramref name="kind"/>, or <see langword="null"/> for <see cref="HudModalKind.None"/>.</summary>
    public HudWindow? this[HudModalKind kind] => _windows[(int)kind];

    public T Register<T>(T window)
        where T : HudWindow
    {
        ArgumentNullException.ThrowIfNull(window);
        if (window.Kind == HudModalKind.None || _windows[(int)window.Kind] is not null)
        {
            throw new InvalidOperationException($"HUD window {window.Kind} cannot be registered.");
        }

        _windows[(int)window.Kind] = window;
        return window;
    }
}
