// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Text;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>A localizer that says every key as itself, with its arguments, so a record does not move with the wording.</summary>
internal sealed class KeyLocalizer : ILocalizer
{
    public string Language => "en";

    public LocaleInfo Locale { get; } = new();

    public LocaleFontFace? Wordmark => null;

    public IReadOnlyList<LocaleInfo> Locales => [];

    public int Version => 1;

    public string Text(string key) => key;

    public bool TryGet(string key, out string text)
    {
        text = key;
        return false;
    }

    public string Format(string key, params ReadOnlySpan<TextArg> args)
    {
        StringBuilder text = new(key);
        foreach (TextArg arg in args)
        {
            _ = text.Append(' ').Append(arg.ToString());
        }

        return text.ToString();
    }

    public string Plural(string key, long count, params ReadOnlySpan<TextArg> args) => this.Format(key, args) + " " + count.ToString(System.Globalization.CultureInfo.InvariantCulture);

    public bool SetLanguage(string code) => false;
}
