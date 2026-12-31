// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Scenes.Language;

/// <summary>
/// The languages of the language page: which match the search, which one is marked and what leaving the first start
/// saves.
/// </summary>
/// <param name="settings">Keeps the player's language.</param>
/// <param name="isFirstStart">Whether the player is asked for the first time.</param>
internal sealed class LanguageSelection(UiSettingsStore settings, bool isFirstStart)
{
    private readonly List<LocaleInfo> _listed = [];

    /// <summary>Gets the languages that match the search.</summary>
    public IReadOnlyList<LocaleInfo> Listed => _listed;

    /// <summary>Gets or sets the marked row of <see cref="Listed"/>.</summary>
    public int Marked { get; set; }

    /// <summary>Gets the row of <see cref="Listed"/> with the language in use; -1 when it is not listed.</summary>
    public int InUseRow
    {
        get
        {
            for (int i = 0; i < _listed.Count; i++)
            {
                if (IsInUse(_listed[i]))
                {
                    return i;
                }
            }

            return -1;
        }
    }

    /// <summary>Gets whether <paramref name="locale"/> is the language in use.</summary>
    public static bool IsInUse(LocaleInfo locale) => string.Equals(locale.Code, GameText.Current.Language, StringComparison.Ordinal);

    /// <summary>Lists the languages whose name or code holds <paramref name="query"/>, marking the one in use.</summary>
    public void Search(string query)
    {
        ArgumentNullException.ThrowIfNull(query);
        _listed.Clear();
        string wanted = query.Trim();
        IReadOnlyList<LocaleInfo> all = GameText.Current.Locales;
        for (int i = 0; i < all.Count; i++)
        {
            LocaleInfo locale = all[i];
            if (wanted.Length == 0 ||
                locale.NativeName.Contains(wanted, StringComparison.OrdinalIgnoreCase) ||
                locale.Code.Contains(wanted, StringComparison.OrdinalIgnoreCase))
            {
                _listed.Add(locale);
            }
        }

        this.Marked = Math.Max(0, this.InUseRow);
    }

    /// <summary>Takes <paramref name="locale"/> into use and saves it; returns whether it was taken.</summary>
    public bool Take(LocaleInfo locale)
    {
        ArgumentNullException.ThrowIfNull(locale);
        return LanguagePreference.Take(settings, locale.Code);
    }

    /// <summary>Saves the language shown when the first start is left with none saved: it asks once.</summary>
    public void Leave()
    {
        if (isFirstStart && settings.Settings.General.Language.Length == 0)
        {
            LanguagePreference.Save(settings);
        }
    }
}
