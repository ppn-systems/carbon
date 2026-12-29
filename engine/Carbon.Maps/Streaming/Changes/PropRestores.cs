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

    private DueTimes? _due;
    private int _slot;

    internal PropRestores(ChunkRevision revision) => _revision = revision;

    /// <summary>Gets how many props wait for their time.</summary>
    public int Count => _atUnixMs.Count;

    internal Entries<int, long> Entries => new(_atUnixMs);

    /// <summary>Has the broken prop on a local tile come back at <paramref name="atUnixMs"/>.</summary>
    public void Schedule(int localX, int localY, long atUnixMs)
    {
        this.WaitUntil(ChunkDelta.ToLocalIndex(localX, localY), atUnixMs);
        _revision.Raise();
    }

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

    internal void Restore(int key, long atUnixMs) => this.WaitUntil(key, atUnixMs);

    /// <summary>Says from now on in <paramref name="due"/>, at <paramref name="slot"/>, when a prop is due here.</summary>
    internal void ReportTo(int slot, DueTimes due)
    {
        _slot = slot;
        _due = due;
        this.ReportEarliest();
    }

    /// <summary>Reports the first time anew, once the props that were due are dealt with.</summary>
    internal void ReportEarliest()
    {
        ulong earliest = DueTimes.Never;
        foreach (KeyValuePair<int, long> entry in _atUnixMs)
        {
            earliest = Math.Min(earliest, TimeOf(entry.Value));
        }

        _due?.Set(_slot, earliest);
    }

    /// <summary>Gets a real time as <see cref="DueTimes"/> keeps it.</summary>
    internal static ulong TimeOf(long unixMs) => (ulong)Math.Max(0L, unixMs);

    private void WaitUntil(int key, long atUnixMs)
    {
        _atUnixMs[key] = atUnixMs;
        _due?.Expect(_slot, TimeOf(atUnixMs));
    }
}
