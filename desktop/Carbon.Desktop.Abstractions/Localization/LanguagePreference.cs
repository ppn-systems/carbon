// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Settings;

namespace Carbon.Desktop.Abstractions.Localization;

/// <summary>The language the player picked: taken into use and saved in one step.</summary>
public static class LanguagePreference
{
    /// <summary>
    /// Takes <paramref name="code"/> into use and saves it in <paramref name="store"/>; a language that cannot be taken
    /// saves nothing and returns <see langword="false"/>.
    /// </summary>
    public static bool Take(UiSettingsStore store, string code)
    {
        ArgumentNullException.ThrowIfNull(store);
        if (!GameText.Current.SetLanguage(code))
        {
            return false;
        }

        Save(store);
        return true;
    }

    /// <summary>Saves the language in use as the player's.</summary>
    public static void Save(UiSettingsStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        store.Settings.General.Language = GameText.Current.Language;
        store.Take(store.Settings.General);
    }
}
