// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.Configuration.Settings;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>The player's two files as a test keeps them: in a temporary folder, or in memory.</summary>
internal static class SettingsFiles
{
    /// <summary>Gets what the settings file at <paramref name="path"/> holds now.</summary>
    public static UiSettings Load(string path) => new UiSettingsStore(path).Settings;

    /// <summary>Gets what the hero's file beside <paramref name="settingsPath"/> holds now.</summary>
    public static HeroStore Heroes(string settingsPath) => new(HeroPathBeside(settingsPath));

    public static string HeroPathBeside(string settingsPath) => Path.ChangeExtension(settingsPath, ".heroes.ini");

    /// <summary>Both files of a player whose settings are at <paramref name="settingsPath"/>.</summary>
    public static PlayerFiles At(string settingsPath) => new(new UiSettingsStore(settingsPath), Heroes(settingsPath));

    /// <summary>Files in memory, set up by <paramref name="set"/>.</summary>
    public static PlayerFiles With(Action<PlayerFiles> set)
    {
        PlayerFiles files = PlayerFiles.InMemory();
        set(files);
        return files;
    }

    /// <summary>Writes the settings file at <paramref name="path"/> with what <paramref name="set"/> makes of it.</summary>
    public static void Write(string path, Action<UiSettings> set)
    {
        UiSettingsStore store = new(path);
        set(store.Settings);
        store.SaveAll();
    }

    /// <summary>Writes every group of <paramref name="store"/>.</summary>
    public static void SaveAll(this UiSettingsStore store)
    {
        store.Save(store.Settings.General);
        store.Save(store.Settings.Display);
        store.Save(store.Settings.Audio);
        store.Save(store.Settings.Keys);
    }
}
