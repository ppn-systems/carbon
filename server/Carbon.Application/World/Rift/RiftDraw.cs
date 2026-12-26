// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Application.World.Arenas;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Hosting;
using Carbon.Contracts.Items;
using Carbon.Economy.Rift;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Rift;

/// <summary>What an offer is made from: the rift world's table, the time of day and the two rules of the server's key.</summary>
internal sealed class RiftDraw(GameplayEntropy entropy, ArenaTicks ticks, TimeProvider time, WorldTables tables)
{
    private long _ordinal;

    public RiftTable? Table => tables.Economy?.Rift;

    public DateTimeOffset Now => time.GetUtcNow();

    public TimeProvider Time => time;

    /// <summary>Gets the rift world's tick on which an offer made now runs out.</summary>
    public ulong OfferDeadline => ticks.Now + ticks.In(this.Table!.OfferSeconds);

    /// <summary>Two different rules from the server's secret key (ADR-106 D5).</summary>
    public (RiftModifier First, RiftModifier Second) Roll()
    {
        ulong tick = ticks.Now;
        DeterministicRandom random = entropy.KeyAt(tick).CreateRandom(GameplayDomain.Rift, tick, (ulong)Interlocked.Increment(ref _ordinal));
        const int Count = (int)RiftModifier.Swarming;
        int first = random.NextInt(0, Count);
        int second = (first + 1 + random.NextInt(0, Count - 1)) % Count;
        return ((RiftModifier)(first + 1), (RiftModifier)(second + 1));
    }
}
