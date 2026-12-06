// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.Hud;

/// <summary>
/// Caches one formatted label for per-frame HUD drawing: <see cref="Get"/> re-formats only when its key changes, so
/// redrawing an unchanged label allocates nothing. Pass a <see langword="static"/> lambda so the delegate is cached too,
/// and put <c>GameText.Current.Version</c> in the key when the text is localized. Keep one instance per on-screen label.
/// </summary>
/// <typeparam name="TKey">Every input of the label, usually a value tuple.</typeparam>
internal sealed class CachedLabel<TKey>
    where TKey : IEquatable<TKey>
{
    private TKey? _key;
    private bool _hasValue;
    private string _value = string.Empty;

    /// <summary>Returns the label for <paramref name="key"/>, formatting it with <paramref name="format"/> only when the key changed.</summary>
    /// <param name="key">The label's inputs.</param>
    /// <param name="format">Builds the label from <paramref name="key"/>.</param>
    /// <returns>The label.</returns>
    public string Get(TKey key, Func<TKey, string> format)
    {
        if (!_hasValue || !key.Equals(_key))
        {
            _value = format(key);
            _key = key;
            _hasValue = true;
        }

        return _value;
    }

    /// <summary>Creates <paramref name="count"/> independent caches, one per row of a list.</summary>
    /// <param name="count">Number of rows.</param>
    /// <returns>The caches.</returns>
    public static CachedLabel<TKey>[] Rows(int count)
    {
        CachedLabel<TKey>[] rows = new CachedLabel<TKey>[count];
        for (int i = 0; i < count; i++)
        {
            rows[i] = new CachedLabel<TKey>();
        }

        return rows;
    }
}
