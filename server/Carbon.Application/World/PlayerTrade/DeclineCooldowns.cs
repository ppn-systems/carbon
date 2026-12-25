// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Application.World.PlayerTrade;

/// <summary>Who has to wait before asking again someone who declined them. Only touched under the world lock.</summary>
/// <param name="ticks">How long they wait.</param>
internal sealed class DeclineCooldowns(ulong ticks)
{
    /// <summary>Seconds a player must wait to ask again someone who declined them.</summary>
    public const int Seconds = 30;

    private readonly Dictionary<(Guid From, Guid To), ulong> _until = new(4);

    /// <summary>Gets the number of waits still remembered.</summary>
    public int Count => _until.Count;

    /// <summary><paramref name="to"/> declined <paramref name="from"/>.</summary>
    public void Start(Guid from, Guid to, ulong now) => _until[(from, to)] = now + ticks;

    /// <summary>Gets whether <paramref name="from"/> still waits to ask <paramref name="to"/>.</summary>
    public bool Holds(Guid from, Guid to, ulong now) => _until.TryGetValue((from, to), out ulong until) && now < until;

    /// <summary>Forgets the waits that ran out. Allocation-free.</summary>
    public void Forget(ulong now)
    {
        foreach (KeyValuePair<(Guid From, Guid To), ulong> entry in _until)
        {
            if (now >= entry.Value)
            {
                _ = _until.Remove(entry.Key);
            }
        }
    }
}
