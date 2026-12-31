// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Views;

namespace Carbon.Desktop.Networking.Core.Entities;

/// <summary>
/// Fixed-capacity list of killed monsters playing their death, oldest first. Preallocated once; when full the oldest entry
/// of the lowest rank is dropped, so a boss outlasts the crowd around it. Advance and copy never allocate. Accessed only under the session's world gate.
/// </summary>
internal sealed class DyingMonsterBuffer
{
    /// <summary>Maximum simultaneously dying monsters.</summary>
    public const int Capacity = 32;

    private readonly DyingMonsterView[] _entries = new DyingMonsterView[Capacity];
    private int _count;

    /// <summary>Starts the death collapse for <paramref name="snapshot"/> (idempotent per network id).</summary>
    public void Add(in RemoteEntityView snapshot)
    {
        for (int i = 0; i < _count; i++)
        {
            if (_entries[i].Entity.NetworkId == snapshot.NetworkId)
            {
                return;
            }
        }

        if (_count == Capacity)
        {
            this.DropLeast();
        }

        _entries[_count++] = new DyingMonsterView(snapshot, 0f);
    }

    /// <summary>Clears every dying monster entry (disconnect or zone change).</summary>
    public void Clear()
    {
        Array.Clear(_entries, 0, _count);
        _count = 0;
    }

    /// <summary>Advances every entry by <paramref name="dt"/> seconds and removes the ones whose collapse finished.</summary>
    public void Advance(float dt)
    {
        int write = 0;
        for (int read = 0; read < _count; read++)
        {
            DyingMonsterView entry = _entries[read];
            float elapsed = entry.ElapsedSeconds + dt;
            // The drawing side may hold a monster standing until the blade arrives, so its entry outlives its death by that.
            if (elapsed >= DyingMonsterView.DurationFor(entry.Entity.Rank) + HeroAttackTiming.MaxContactSeconds)
            {
                continue;
            }

            _entries[write++] = entry with { ElapsedSeconds = elapsed };
        }

        Array.Clear(_entries, write, _count - write);
        _count = write;
    }

    private void DropLeast()
    {
        int drop = 0;
        for (int i = 1; i < _count; i++)
        {
            if (_entries[i].Entity.Rank < _entries[drop].Entity.Rank)
            {
                drop = i;
            }
        }

        Array.Copy(_entries, drop + 1, _entries, drop, _count - drop - 1);
        _count--;
    }

    /// <summary>Copies the live entries into <paramref name="destination"/>; returns how many were written.</summary>
    public int CopyTo(Span<DyingMonsterView> destination)
    {
        int written = Math.Min(_count, destination.Length);
        _entries.AsSpan(0, written).CopyTo(destination);
        return written;
    }
}
