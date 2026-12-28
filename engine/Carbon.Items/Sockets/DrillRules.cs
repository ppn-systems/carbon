// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Immutable;

namespace Carbon.Items.Sockets;

/// <summary>
/// What an attempt at drilling a socket costs and how likely it is (ADR-197 D6), compiled from the <c>drill</c> block of
/// <c>gems.json</c>: one drill bit and gold by the item's tier, with a chance for each socket.
/// </summary>
public sealed class DrillRules
{
    private readonly ImmutableArray<float> _chances;
    private readonly ImmutableArray<long> _goldByTier;

    internal DrillRules(uint bitItemId, ImmutableArray<float> chances, ImmutableArray<long> goldByTier)
    {
        this.BitItemId = bitItemId;
        _chances = chances;
        _goldByTier = goldByTier;
    }

    /// <summary>Gets the drill bit one attempt takes.</summary>
    public uint BitItemId { get; }

    /// <summary>Gets the chance, in <c>(0, 1]</c>, that an attempt opens socket <paramref name="socket"/>.</summary>
    /// <param name="socket">Socket index.</param>
    public float ChanceOf(int socket) => _chances[Math.Clamp(socket, 0, _chances.Length - 1)];

    /// <summary>Gets the gold of one attempt on an item of <paramref name="tier"/>.</summary>
    /// <param name="tier">Item tier, from 1.</param>
    public long GoldOf(int tier) => _goldByTier[Math.Clamp(tier, 1, _goldByTier.Length) - 1];
}
