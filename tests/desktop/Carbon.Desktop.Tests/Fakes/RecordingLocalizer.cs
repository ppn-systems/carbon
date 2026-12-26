// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>A real localizer that keeps every line it filled in, so a test reads what a widget wrote.</summary>
internal sealed class RecordingLocalizer(Localizer inner) : ILocalizer
{
    public List<string> Written { get; } = [];

    public string Language => inner.Language;

    public LocaleInfo Locale => inner.Locale;

    public LocaleFontFace? Wordmark => inner.Wordmark;

    public IReadOnlyList<LocaleInfo> Locales => inner.Locales;

    public int Version => inner.Version;

    public string Text(string key) => inner.Text(key);

    public bool TryGet(string key, out string text) => inner.TryGet(key, out text);

    public string Format(string key, params ReadOnlySpan<TextArg> args) => this.Keep(inner.Format(key, args));

    public string Plural(string key, long count, params ReadOnlySpan<TextArg> args) => this.Keep(inner.Plural(key, count, args));

    public bool SetLanguage(string code) => inner.SetLanguage(code);

    private string Keep(string text)
    {
        this.Written.Add(text);
        return text;
    }
}
