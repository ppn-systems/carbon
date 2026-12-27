// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Maps.Streaming.Changes;

/// <summary>
/// The broken props of a chunk that come back at a time of the real clock, not after ticks: a motherlode (ADR-194 D10).
/// It counts while the server is down, and is stored. It is not sent.
/// </summary>
public sealed class PropRestores
{
    private readonly ChunkRevision _revision;
    private readonly Dictionary<int, long> _atUnixMs = [];

    internal PropRestores(ChunkRevision revision) => _revision = revision;

    /// <summary>Gets how many props wait for their time.</summary>
    public int Count => _atUnixMs.Count;

    internal Entries<int, long> Entries => new(_atUnixMs);

    /// <summary>Has the broken prop on a local tile come back at <paramref name="atUnixMs"/>.</summary>
    public void Schedule(int localX, int localY, long atUnixMs)
    {
        _atUnixMs[ChunkDelta.ToLocalIndex(localX, localY)] = atUnixMs;
        _revision.Raise();
    }

    /// <summary>Gets the time the prop on a local tile index comes back at.</summary>
    public bool TryGet(int key, out long atUnixMs) => _atUnixMs.TryGetValue(key, out atUnixMs);

    /// <summary>Adds the local tile index of every prop whose time has come to <paramref name="due"/>.</summary>
    public void CollectDue(long nowUnixMs, List<int> due)
    {
        ArgumentNullException.ThrowIfNull(due);
        foreach (KeyValuePair<int, long> entry in _atUnixMs)
        {
            if (entry.Value <= nowUnixMs)
            {
                due.Add(entry.Key);
            }
        }
    }

    internal void Forget(int key) => _ = _atUnixMs.Remove(key);

    internal void Restore(int key, long atUnixMs) => _atUnixMs[key] = atUnixMs;
}
