// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text;
using Carbon.Desktop.Abstractions.Configuration;

namespace Carbon.Desktop.Rendering.Hud;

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

    public static void Save(UiSettings settings, string? filePath = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        string path = string.IsNullOrWhiteSpace(filePath) ? s_settingsPath : filePath;
        try
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                _ = Directory.CreateDirectory(dir);
            }

            File.WriteAllLines(path, settings.ToIniLines(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Ignore disk write failure on restricted environments.
        }
    }
}
