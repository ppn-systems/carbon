// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Abstractions.Configuration.Settings;

/// <summary>
/// The window's lines of the settings file. They are apart from <see cref="UiSettingsStore"/> because the window changes on
/// its own (F11): each writes its own lines and neither the other's.
/// </summary>
/// <param name="path">The settings file.</param>
public sealed class WindowPreferenceFile(string path)
{
    /// <summary>The window as the file has it; defaults where it says nothing usable.</summary>
    public WindowPreferences Load()
    {
        WindowFileGroup window = new();
        UiSettingsStore.Open(path, System.IO.TextWriter.Null).Load(window);
        return window.Value;
    }

    /// <summary>Writes the window's lines.</summary>
    public void Save(WindowPreferences window)
    {
        ArgumentNullException.ThrowIfNull(window);
        _ = UiSettingsStore.Open(path, diagnostics: null).Save(new WindowFileGroup { Value = window });
    }
}
