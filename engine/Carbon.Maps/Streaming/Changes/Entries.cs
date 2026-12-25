// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Maps.Streaming.Changes;

/// <summary>A dictionary of a part, to read without allocating: nothing can be written through it.</summary>
/// <param name="source">The dictionary.</param>
internal readonly struct Entries<TKey, TValue>(Dictionary<TKey, TValue> source)
    where TKey : notnull
{
    public int Count => source.Count;

    public TValue this[TKey key] => source[key];

    public Dictionary<TKey, TValue>.KeyCollection Keys => source.Keys;

    public Dictionary<TKey, TValue>.ValueCollection Values => source.Values;

    public Dictionary<TKey, TValue>.Enumerator GetEnumerator() => source.GetEnumerator();
}
