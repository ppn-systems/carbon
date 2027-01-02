// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Carbon.App.Abstractions.Configuration.Input;

namespace Carbon.App.Abstractions.Localization;

/// <summary>
/// Default <see cref="ILocalizer"/> over a <see cref="LocaleCatalog"/>. Every value is precompiled into a
/// <see cref="TextTemplate"/> when its language is activated, so lookups and placeholder-free values never allocate.
/// Words may be asked for from any thread, also words no language file has.
/// </summary>
public sealed class Localizer : ILocalizer, IOverlayLocalizer
{
    /// <summary>The start of a placeholder that names the key of an action, e.g. <c>{key_craft}</c>.</summary>
    public const string KeyPlaceholder = "{key_";

    private readonly LocaleCatalog _catalog;
    // The two that a lookup writes; every other table is whole before a reader can see it.
    private readonly ConcurrentDictionary<string, bool> _reportedMissing = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, TextTemplate> _missingKeys = new(StringComparer.Ordinal);
    private readonly Action<string> _reportMissing;
    private readonly KeyBindings _keys = new();
    private readonly string[] _compactKeyNames = new string[KeyBindings.ActionCount];
    private Dictionary<string, TextTemplate> _fallback = null!; // Rebuild fills these three in the constructor.
    private Dictionary<string, TextTemplate> _active = null!;
    private string?[] _keyNames = null!;
    private LocaleInfo _locale;

    /// <summary>
    /// Initializes a new instance of the <see cref="Localizer"/> class with the catalog's default locale active.
    /// </summary>
    /// <param name="catalog">Loaded locale files.</param>
    /// <param name="reportMissing">
    /// Receives one message per missing key and language, on the thread that asked (defaults to standard error).
    /// </param>
    public Localizer(LocaleCatalog catalog, Action<string>? reportMissing = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        _catalog = catalog;
        _reportMissing = reportMissing ?? (static message => Console.Error.WriteLine(message));
        _locale = this.FindLocale(catalog.Manifest.DefaultLocale) ?? this.FindLocale(LocaleCatalog.FallbackLocale) ?? new LocaleInfo { Code = LocaleCatalog.FallbackLocale, NativeName = "English" };
        this.Rebuild();
    }

    /// <inheritdoc/>
    public event Action? LanguageChanged;

    /// <inheritdoc/>
    public string Language => _locale.Code;

    /// <inheritdoc/>
    public LocaleInfo Locale => _locale;

    /// <inheritdoc/>
    public LocaleFontFace? Wordmark => _catalog.Manifest.Wordmark;

    /// <inheritdoc/>
    public IReadOnlyList<LocaleInfo> Locales => _catalog.Manifest.Locales;

    /// <inheritdoc/>
    public int Version { get; private set; }

    /// <inheritdoc/>
    public bool SetLanguage(string code)
    {
        ArgumentNullException.ThrowIfNull(code);
        LocaleInfo? locale = this.FindLocale(code.Trim().ToLowerInvariant());
        if (locale is null)
        {
            return false;
        }

        if (string.Equals(locale.Code, _locale.Code, StringComparison.Ordinal))
        {
            return true;
        }

        _locale = locale;
        _reportedMissing.Clear();
        this.Rebuild();
        this.Version++;
        this.LanguageChanged?.Invoke();
        return true;
    }

    /// <inheritdoc/>
    public int ApplyOverlays(IReadOnlyList<string> localizationDirectories) =>
        this.ApplyModOverlays(localizationDirectories);

    /// <summary>
    /// Applies community mod localization overlay directories and recompiles active templates (ADR-069).
    /// </summary>
    internal int ApplyModOverlays(IReadOnlyList<string> localizationDirectories)
    {
        ArgumentNullException.ThrowIfNull(localizationDirectories);
        int applied = 0;
        for (int i = 0; i < localizationDirectories.Count; i++)
        {
            applied += _catalog.ApplyOverlayDirectory(localizationDirectories[i]);
        }

        if (applied > 0)
        {
            _reportedMissing.Clear();
            _missingKeys.Clear();
            this.Rebuild();
            this.Version++;
            this.LanguageChanged?.Invoke();
        }

        return applied;
    }

    /// <summary>
    /// Names keys in every <c>{key_&lt;action&gt;}</c> placeholder from <paramref name="keys"/> (a copy is kept), and
    /// raises <see cref="Version"/> so cached text is formatted again.
    /// </summary>
    public void UseKeys(KeyBindings keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        if (_keys.SameAs(keys))
        {
            return;
        }

        _keys.CopyFrom(keys);
        this.Rebuild();
        this.Version++;
    }

    internal KeyBindings Keys => _keys;

    /// <summary>Gets the name of the key of <paramref name="action"/>; allocation-free.</summary>
    public string KeyName(GameAction action)
    {
        // Held once, so a name read before a rebuild is not kept in the names made after it.
        string?[] names = _keyNames;
        return names[(int)action] ??= KeyNames.Of(_keys[action], this.Text);
    }

    /// <summary>Gets the short name of the key of <paramref name="action"/> for a slot corner; allocation-free.</summary>
    public string CompactKeyName(GameAction action) => _compactKeyNames[(int)action];

    /// <inheritdoc/>
    public string Text(string key)
    {
        TextTemplate template = this.Resolve(key);
        return template.LiteralText ?? template.Source;
    }

    /// <inheritdoc/>
    public bool TryGet(string key, out string text)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (_active.TryGetValue(key, out TextTemplate? template) || _fallback.TryGetValue(key, out template))
        {
            text = template.LiteralText ?? template.Source;
            return true;
        }

        text = key;
        return false;
    }

    internal bool TryGetDerived(string prefix, string id, string suffix, out string text)
    {
        int totalLength = prefix.Length + id.Length + suffix.Length;
        if (totalLength <= 128)
        {
            Span<char> buffer = stackalloc char[128];
            prefix.AsSpan().CopyTo(buffer);
            id.AsSpan().CopyTo(buffer[prefix.Length..]);
            suffix.AsSpan().CopyTo(buffer[(prefix.Length + id.Length)..]);
            ReadOnlySpan<char> key = buffer[..totalLength];

            if (_active.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(key, out TextTemplate? template) ||
                _fallback.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(key, out template))
            {
                text = template.LiteralText ?? template.Source;
                return true;
            }

            text = string.Empty;
            return false;
        }

        return this.TryGet(string.Concat(prefix, id, suffix), out text);
    }

    /// <inheritdoc/>
    public string Format(string key, params ReadOnlySpan<TextArg> args) => this.Resolve(key).Format(_locale.Numbers, args);

    /// <inheritdoc/>
    public string Plural(string key, long count, params ReadOnlySpan<TextArg> args)
    {
        ArgumentNullException.ThrowIfNull(key);
        string category = PluralRules.Select(_locale.Code, count);
        string formKey = string.Concat(key, ".", category);
        TextTemplate template = this.TryResolve(formKey) ?? this.Resolve(string.Concat(key, ".", PluralRules.Other));

        TextArg countArg = new("count", count);
        if (args.Length == 0)
        {
            return template.Format(_locale.Numbers, new ReadOnlySpan<TextArg>(in countArg));
        }

        TextArg[] all = new TextArg[args.Length + 1];
        all[0] = countArg;
        args.CopyTo(all.AsSpan(1));
        return template.Format(_locale.Numbers, all);
    }

    private TextTemplate Resolve(string key) => this.TryResolve(key) ?? this.Missing(key);

    private TextTemplate? TryResolve(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (_active.TryGetValue(key, out TextTemplate? template))
        {
            return template;
        }

        if (!ReferenceEquals(_active, _fallback) && _fallback.TryGetValue(key, out template))
        {
            if (this.IsFirstMiss(key))
            {
                _reportMissing($"[i18n] Missing '{key}' in '{_locale.Code}', using '{LocaleCatalog.FallbackLocale}'.");
            }

            return template;
        }

        return null;
    }

    private TextTemplate Missing(string key)
    {
        if (this.IsFirstMiss(key))
        {
            _reportMissing($"[i18n] Missing key '{key}' in '{_locale.Code}' and '{LocaleCatalog.FallbackLocale}'.");
        }

        return _missingKeys.GetOrAdd(key, static missing => TextTemplate.Literal(missing));
    }

    // TryAdd takes a lock even for a key it holds, so a known key is only read.
    private bool IsFirstMiss(string key) => !_reportedMissing.ContainsKey(key) && _reportedMissing.TryAdd(key, true);

    private LocaleInfo? FindLocale(string code)
    {
        List<LocaleInfo> locales = _catalog.Manifest.Locales;
        for (int i = 0; i < locales.Count; i++)
        {
            if (string.Equals(locales[i].Code, code, StringComparison.Ordinal))
            {
                return locales[i];
            }
        }

        return null;
    }

    // Key names are written into the values when they are compiled, so a lookup stays a plain read.
    private void Rebuild()
    {
        _fallback = this.Compile(_catalog.GetTable(LocaleCatalog.FallbackLocale));
        _active = string.Equals(_locale.Code, LocaleCatalog.FallbackLocale, StringComparison.Ordinal)
            ? _fallback
            : this.Compile(_catalog.GetTable(_locale.Code));

        _keyNames = new string?[KeyBindings.ActionCount]; // named when first asked for, so a catalog without the labels reports nothing
        for (int i = 0; i < _compactKeyNames.Length; i++)
        {
            _compactKeyNames[i] = KeyNames.Compact(_keys[(GameAction)i]);
        }
    }

    private Dictionary<string, TextTemplate> Compile(IReadOnlyDictionary<string, string> table)
    {
        Dictionary<string, TextTemplate> compiled = new(table.Count, StringComparer.Ordinal);
        foreach (KeyValuePair<string, string> pair in table)
        {
            string value = pair.Value.Contains(KeyPlaceholder, StringComparison.Ordinal) ? this.NameKeys(pair.Value, table) : pair.Value;
            compiled[pair.Key] = TextTemplate.TryParse(value, out TextTemplate template, out _) ? template : TextTemplate.Literal(value);
        }

        return compiled;
    }

    private string NameKeys(string value, IReadOnlyDictionary<string, string> table)
    {
        for (int i = 0; i < KeyBindings.ActionCount; i++)
        {
            GameAction action = (GameAction)i;
            string placeholder = string.Concat(KeyPlaceholder, KeyBindings.Id(action), "}");
            if (value.Contains(placeholder, StringComparison.Ordinal))
            {
                string name = KeyNames.Of(_keys[action], key => table.TryGetValue(key, out string? text) || _catalog.GetTable(LocaleCatalog.FallbackLocale).TryGetValue(key, out text) ? text : key);
                value = value.Replace(placeholder, name, StringComparison.Ordinal);
            }
        }

        return value;
    }
}
