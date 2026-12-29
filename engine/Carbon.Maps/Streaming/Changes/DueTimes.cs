// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Streaming.Changes;

/// <summary>
/// For each edited chunk, a time before which nothing in it is due, side by side: a world with thousands of edited chunks
/// finds the few with something to do in one short read. Call under the world lock.
/// </summary>
internal sealed class DueTimes
{
    /// <summary>The time of a chunk where nothing waits.</summary>
    public const ulong Never = ulong.MaxValue;

    private ulong[] _earliest = new ulong[64];
    private int _count;

    /// <summary>Sets the time of a chunk, and makes room for it when it is the next one.</summary>
    /// <param name="slot">The place of the chunk.</param>
    /// <param name="earliest">When the first thing in it is due, or <see cref="Never"/>.</param>
    public void Set(int slot, ulong earliest)
    {
        if (slot >= _earliest.Length)
        {
            Array.Resize(ref _earliest, _earliest.Length * 2);
        }

        _count = Math.Max(_count, slot + 1);
        _earliest[slot] = earliest;
    }

    /// <summary>Notes that something in a chunk is now due at <paramref name="at"/>.</summary>
    /// <param name="slot">The place of the chunk.</param>
    /// <param name="at">When it is due.</param>
    public void Expect(int slot, ulong at) => _earliest[slot] = Math.Min(_earliest[slot], at);

    /// <summary>Returns the first chunk from <paramref name="slot"/> on where something may be due, or -1.</summary>
    /// <param name="slot">Where to start.</param>
    /// <param name="now">The time now.</param>
    public int Next(int slot, ulong now)
    {
        int found = _earliest.AsSpan(slot, _count - slot).IndexOfAnyInRange(0UL, now);
        return found < 0 ? -1 : slot + found;
    }
}
