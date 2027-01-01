// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.App.Abstractions.Configuration.Input;
using Carbon.App.Abstractions.Configuration.Profiles;

namespace Carbon.App.Abstractions.Configuration.Settings;

/// <summary>
/// The preferences in use, kept in <c>settings.ini</c> one fact per line, and the one way a change of them is taken: saved,
/// then told to whoever listens. The file also holds the window's lines, which <see cref="WindowPreferenceFile"/> writes.
/// </summary>
public sealed class UiSettingsStore
{
    private const string Header = "; Carbon client settings. CARBON_LANG overrides general.language.";

    private readonly PlayerGroupFile _file;

    /// <summary>Initializes a new instance of the <see cref="UiSettingsStore"/> class from <paramref name="path"/>.</summary>
    /// <param name="path">The settings file; <see langword="null"/> keeps the settings in memory only.</param>
    /// <param name="diagnostics">Told about every unusable line; the error console when <see langword="null"/>.</param>
    public UiSettingsStore(string? path = null, TextWriter? diagnostics = null)
    {
        _file = Open(path, diagnostics);
        _file.Load(this.Settings.General, this.Settings.Display, this.Settings.Audio, this.Settings.Keys, new WindowFileGroup());
    }

    /// <summary>Raised when a group of <see cref="Settings"/> changed.</summary>
    public event Action<IPlayerFileGroup>? Changed;

    /// <summary>Gets the player's own settings file.</summary>
    public static string PlayerPath => PlayerDataFolder.Of("settings.ini");

    /// <summary>Gets the settings file in the player's folder.</summary>
    public static string PathIn(string playerFolder) => Path.Combine(playerFolder, "settings.ini");

    /// <summary>Gets the preferences in use.</summary>
    public UiSettings Settings { get; } = new();

    /// <summary>Saves a changed group of <see cref="Settings"/> and tells it.</summary>
    public void Take(IPlayerFileGroup group)
    {
        this.Save(group);
        this.Tell(group);
    }

    /// <summary>Tells a change that is not to be written yet, as of a slider still held.</summary>
    public void Tell(IPlayerFileGroup group) => this.Changed?.Invoke(group);

    /// <summary>Writes a group, leaving the other lines of the file as they stand.</summary>
    public void Save(IPlayerFileGroup group) => _ = _file.Save(group);

    internal static PlayerGroupFile Open(string? path, TextWriter? diagnostics) => new(
        path,
        diagnostics,
        static () => [new GeneralSettings(), new DisplaySettings(), new AudioSettings(), new KeySettings(), new WindowFileGroup()],
        Header);
}
