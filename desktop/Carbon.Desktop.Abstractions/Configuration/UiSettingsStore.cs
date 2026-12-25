// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;

namespace Carbon.Desktop.Abstractions.Configuration;

/// <summary>
/// File-system persistence for <see cref="UiSettings"/> stored as <c>settings.ini</c> in the user's local
/// configuration directory (SRP).
/// </summary>
internal static class UiSettingsStore
{
    private static readonly string s_configDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Carbon");

    private static readonly string s_settingsPath = Path.Combine(s_configDirectory, "settings.ini");

    public static UiSettings LoadOrDefault(string? filePath = null)
    {
        UiSettings settings = new();
        if (!string.IsNullOrWhiteSpace(filePath))
        {
            settings.SourcePath = filePath;
        }

        try
        {
            settings.Apply(Open(filePath).Read());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"[Settings] The settings file cannot be read, using the defaults: {ex.Message}");
            settings.MissedFile = true;
        }

        return settings;
    }

    public static WindowPreferences LoadWindow(string? filePath = null)
    {
        try
        {
            return WindowPreferences.Read(Open(filePath).Read());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // LoadOrDefault reports it.
            return new WindowPreferences();
        }
    }

    public static void Save(UiSettings settings, string? filePath = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        PlayerIniFile file = Open(string.IsNullOrWhiteSpace(filePath) ? settings.SourcePath : filePath);
        try
        {
            Write(file, settings, WindowPreferences.Read(file.Read()), settings.MissedFile);
            settings.MissedFile = false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"[Settings] Not saved: {ex.Message}");
        }
    }

    public static void SaveWindow(WindowPreferences window, string? filePath = null)
    {
        ArgumentNullException.ThrowIfNull(window);
        PlayerIniFile file = Open(filePath);
        try
        {
            // The window saves on its own, also on close: the other sections stay as the file has them.
            UiSettings settings = new();
            settings.Apply(file.Read());
            Write(file, settings, window, keepCopy: false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"[Settings] Window not saved: {ex.Message}");
        }
    }

    private static PlayerIniFile Open(string? filePath) =>
        new(string.IsNullOrWhiteSpace(filePath) ? s_settingsPath : filePath);

    private static void Write(PlayerIniFile file, UiSettings settings, WindowPreferences window, bool keepCopy) =>
        file.Write([.. settings.ToIniLines(), string.Empty, .. window.ToIniLines()], keepCopy);
}
