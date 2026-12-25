// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Maps.Streaming.Changes;

/// <summary>A set of a part, to read without allocating: nothing can be written through it.</summary>
/// <param name="source">The set.</param>
internal readonly struct SetEntries<T>(HashSet<T> source)
{
    public int Count => source.Count;

    public HashSet<T>.Enumerator GetEnumerator() => source.GetEnumerator();
}
