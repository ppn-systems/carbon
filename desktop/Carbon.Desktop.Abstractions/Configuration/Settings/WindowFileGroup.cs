// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Desktop.Abstractions.Configuration.Profiles;

namespace Carbon.Desktop.Abstractions.Configuration.Settings;

/// <summary>The window's lines of the settings file.</summary>
internal sealed class WindowFileGroup : IPlayerFileGroup
{
    public WindowPreferences Value { get; set; } = new();

    public string Prefix => "window";

    public bool TryRead(string name, string value)
    {
        value = value.Trim();
        WindowPreferences? read = name switch
        {
            "mode" when value is "windowed" or "borderless" or "fullscreen" => this.Value with { Mode = value },
            "full_mode" when value is "borderless" or "fullscreen" => this.Value with { FullMode = value },
            "size" when TryParseSize(value, out int width, out int height) => this.Value with { Width = width, Height = height },
            "vsync" when bool.TryParse(value, out bool vsync) => this.Value with { VSync = vsync },
            "frame_cap" when SettingText.TryRead(value, out int cap) && WindowPreferences.FrameCaps.Contains(cap) =>
                this.Value with { FrameCap = cap },
            _ => null,
        };
        this.Value = read ?? this.Value;
        return read is not null;
    }

    public IEnumerable<(string Name, string Value)> Entries() =>
    [
        ("mode", this.Value.Mode),
        ("full_mode", this.Value.FullMode),
        ("size", string.Create(CultureInfo.InvariantCulture, $"{this.Value.Width}x{this.Value.Height}")),
        ("vsync", SettingText.Of(this.Value.VSync)),
        ("frame_cap", SettingText.Of(this.Value.FrameCap)),
    ];

    private static bool TryParseSize(string value, out int width, out int height)
    {
        width = 0;
        height = 0;
        string[] parts = value.Split('x', StringSplitOptions.TrimEntries);
        return parts.Length == 2 && SettingText.TryRead(parts[0], out width) && SettingText.TryRead(parts[1], out height);
    }
}
