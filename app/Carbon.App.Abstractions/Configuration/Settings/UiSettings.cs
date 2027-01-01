// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Configuration.Input;

namespace Carbon.App.Abstractions.Configuration.Settings;

/// <summary>The player's preferences, by what they are about. <see cref="UiSettingsStore"/> keeps them.</summary>
public sealed class UiSettings
{
    /// <summary>Gets the language.</summary>
    public GeneralSettings General { get; } = new();

    /// <summary>Gets what the player sees.</summary>
    public DisplaySettings Display { get; } = new();

    /// <summary>Gets the sound.</summary>
    public AudioSettings Audio { get; } = new();

    /// <summary>Gets the keys.</summary>
    public KeySettings Keys { get; } = new();
}
