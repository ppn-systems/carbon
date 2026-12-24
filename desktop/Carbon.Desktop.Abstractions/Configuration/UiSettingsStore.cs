// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text;
using Carbon.Desktop.Abstractions.Configuration.Ini;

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
        string path = string.IsNullOrWhiteSpace(filePath) ? s_settingsPath : filePath;
        UiSettings settings = new();
        if (!string.IsNullOrWhiteSpace(filePath))
        {
            settings.SourcePath = filePath;
        }

        try
        {
            if (File.Exists(path))
            {
                settings.Apply(IniDocument.Load(path));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Keep default settings if local config directory is read-only.
        }
        catch (IniFormatException ex)
        {
            Console.Error.WriteLine($"[Settings] Ignoring malformed settings file: {ex.Message}");
        }

        return settings;
    }

    public static WindowPreferences LoadWindow(string? filePath = null)
    {
        string path = string.IsNullOrWhiteSpace(filePath) ? s_settingsPath : filePath;
        try
        {
            if (File.Exists(path))
            {
                return WindowPreferences.Read(IniDocument.Load(path));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or IniFormatException)
        {
            // LoadOrDefault reports a malformed file; an unreadable one leaves the defaults.
        }

        return new WindowPreferences();
    }

    public static void Save(UiSettings settings, string? filePath = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        string path = !string.IsNullOrWhiteSpace(filePath)
            ? filePath
            : !string.IsNullOrWhiteSpace(settings.SourcePath)
                ? settings.SourcePath
                : s_settingsPath;
        Write(settings, LoadWindow(path), path);
    }

    public static void SaveWindow(WindowPreferences window, string? filePath = null)
    {
        ArgumentNullException.ThrowIfNull(window);
        string path = string.IsNullOrWhiteSpace(filePath) ? s_settingsPath : filePath;

        // The window saves on its own, also on close: it must not replace a file it cannot read with defaults.
        UiSettings settings = new();
        try
        {
            if (File.Exists(path))
            {
                settings.Apply(IniDocument.Load(path));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or IniFormatException)
        {
            Console.Error.WriteLine($"[Settings] Window not saved, the settings file cannot be read: {ex.Message}");
            return;
        }

        Write(settings, window, path);
    }

    private static void Write(UiSettings settings, WindowPreferences window, string path)
    {
        string? tmpPath = null;

        try
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                _ = Directory.CreateDirectory(dir);
            }

            tmpPath = $"{path}.{Guid.NewGuid():N}.tmp";
            File.WriteAllLines(tmpPath, [.. settings.ToIniLines(), string.Empty, .. window.ToIniLines()], new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Move(tmpPath, path, overwrite: true);
            tmpPath = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Ignore disk write failure on restricted environments.
        }
        finally
        {
            if (tmpPath is not null && File.Exists(tmpPath))
            {
                try
                {
                    File.Delete(tmpPath);
                }
                catch (IOException)
                {
                }
            }
        }
    }
}
