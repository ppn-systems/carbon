// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World;

namespace Carbon.Desktop.Networking.Replication;

/// <summary>
/// Fixed-capacity ring of killed monsters playing their death collapse. Preallocated once; when full the oldest entry
/// is dropped. Advance and copy never allocate. Accessed only under the session's world gate.
/// </summary>
internal sealed class DyingMonsterBuffer
{
    /// <summary>Maximum simultaneously dying monsters; older entries are dropped first.</summary>
    public const int Capacity = 32;

    private readonly DyingMonsterView[] _entries = new DyingMonsterView[Capacity];
    private int _count;

    /// <summary>Number of monsters currently dying.</summary>
    public int Count => _count;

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
            Array.Copy(_entries, 1, _entries, 0, Capacity - 1);
            _count--;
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
            if (elapsed >= DyingMonsterView.DeathDurationSeconds)
            {
                continue;
            }

            _entries[write++] = entry with { ElapsedSeconds = elapsed };
        }

        Array.Clear(_entries, write, _count - write);
        _count = write;
    }

    /// <summary>Copies the live entries into <paramref name="destination"/>; returns how many were written.</summary>
    public int CopyTo(Span<DyingMonsterView> destination)
    {
        int written = Math.Min(_count, destination.Length);
        _entries.AsSpan(0, written).CopyTo(destination);
        return written;
    }
}
