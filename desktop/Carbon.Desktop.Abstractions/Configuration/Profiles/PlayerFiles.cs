// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Settings;

namespace Carbon.Desktop.Abstractions.Configuration.Profiles;

/// <summary>What this computer keeps of the player: the preferences and the heroes, each in its own file.</summary>
public sealed record PlayerFiles(UiSettingsStore Settings, HeroStore Heroes)
{
    /// <summary>The player's own files.</summary>
    public static PlayerFiles OfPlayer() => new(new UiSettingsStore(UiSettingsStore.PlayerPath), new HeroStore(HeroStore.PlayerPath));

    /// <summary>Preferences and heroes that are kept in memory only.</summary>
    public static PlayerFiles InMemory() => new(new UiSettingsStore(), new HeroStore());
}
