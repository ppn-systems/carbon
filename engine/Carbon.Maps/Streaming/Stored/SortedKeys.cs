// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Maps.Streaming.Stored;

/// <summary>Puts the keys of a section in order, so equal deltas give equal bytes.</summary>
internal static class SortedKeys
{
    public static RentedKeys<TKey> Of<TKey, TValue>(Dictionary<TKey, TValue> source)
        where TKey : notnull
    {
        RentedKeys<TKey> keys = new(source.Count);
        foreach (TKey key in source.Keys)
        {
            keys.Add(key);
        }

        keys.Sort();
        return keys;
    }

    public static RentedKeys<int> Of(HashSet<int> source)
    {
        RentedKeys<int> keys = new(source.Count);
        foreach (int key in source)
        {
            keys.Add(key);
        }

        keys.Sort();
        return keys;
    }
}
