// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Configuration.Settings;

namespace Carbon.App.Abstractions.Configuration.Profiles;

/// <summary>What this computer keeps of the player: the preferences and the heroes, each in its own file.</summary>
public sealed record PlayerFiles(UiSettingsStore Settings, HeroStore Heroes)
{
    /// <summary>The player's own files.</summary>
    public static PlayerFiles OfPlayer() => new(new UiSettingsStore(UiSettingsStore.PlayerPath), new HeroStore(HeroStore.PlayerPath));

    /// <summary>The player's files in <paramref name="playerFolder"/>.</summary>
    public static PlayerFiles OfPlayer(string playerFolder) =>
        new(new UiSettingsStore(UiSettingsStore.PathIn(playerFolder)), new HeroStore(HeroStore.PathIn(playerFolder)));

    /// <summary>Preferences and heroes that are kept in memory only.</summary>
    public static PlayerFiles InMemory() => new(new UiSettingsStore(), new HeroStore());
}
