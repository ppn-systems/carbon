// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Views;

namespace Carbon.Desktop.Networking.Core.Entities;

/// <summary>
/// Fixed-capacity short-TTL cache of monsters that recently despawned without a prior lethal health update.
/// Handles the UDP/TCP race where <c>EntityLeftViewEvent</c> arrives slightly ahead of <c>CombatHitEvent(isKilled: true)</c>,
/// letting the hit restore the monster's death animation and world position while AoI exits expire silently.
/// Accessed only under the session's world gate.
/// </summary>
internal sealed class RecentDespawnBuffer
{
    /// <summary>Maximum stashed despawns held awaiting a delayed killing hit.</summary>
    public const int Capacity = 32;

    private const float TtlSeconds = 1.5f;

    private readonly Entry[] _entries = new Entry[Capacity];
    private int _count;

    /// <summary>Stashes <paramref name="snapshot"/> for at most <see cref="TtlSeconds"/> seconds.</summary>
    public void Add(in RemoteEntityView snapshot)
    {
        for (int i = 0; i < _count; i++)
        {
            if (_entries[i].View.NetworkId == snapshot.NetworkId)
            {
                _entries[i] = new Entry(snapshot, 0f);
                return;
            }
        }

        if (_count == Capacity)
        {
            Array.Copy(_entries, 1, _entries, 0, Capacity - 1);
            _count--;
        }

        _entries[_count++] = new Entry(snapshot, 0f);
    }

    /// <summary>Returns the stashed view for <paramref name="networkId"/> without removing it (used by non-lethal hits).</summary>
    public bool TryPeek(ulong networkId, out RemoteEntityView view)
    {
        for (int i = 0; i < _count; i++)
        {
            if (_entries[i].View.NetworkId == networkId)
            {
                view = _entries[i].View;
                return true;
            }
        }

        view = default;
        return false;
    }

    /// <summary>Removes and returns the stashed view for <paramref name="networkId"/> if present.</summary>
    public bool TryTake(ulong networkId, out RemoteEntityView view)
    {
        for (int i = 0; i < _count; i++)
        {
            if (_entries[i].View.NetworkId == networkId)
            {
                view = _entries[i].View;
                int last = _count - 1;
                if (i != last)
                {
                    _entries[i] = _entries[last];
                }

                _entries[last] = default;
                _count = last;
                return true;
            }
        }

        view = default;
        return false;
    }

    /// <summary>Advances entry ages by <paramref name="dt"/> seconds and drops expired AoI exits.</summary>
    public void Advance(float dt)
    {
        int write = 0;
        for (int read = 0; read < _count; read++)
        {
            Entry entry = _entries[read];
            float age = entry.AgeSeconds + dt;
            if (age >= TtlSeconds)
            {
                continue;
            }

            _entries[write++] = entry with { AgeSeconds = age };
        }

        Array.Clear(_entries, write, _count - write);
        _count = write;
    }

    /// <summary>Clears every stashed entry (disconnect or zone change).</summary>
    public void Clear()
    {
        Array.Clear(_entries, 0, _count);
        _count = 0;
    }

    private readonly record struct Entry(RemoteEntityView View, float AgeSeconds);
}
