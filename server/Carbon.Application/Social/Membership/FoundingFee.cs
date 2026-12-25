// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Commerce;

namespace Carbon.Application.Social.Membership;

/// <summary>The gold it costs to found a guild; founding is free without a world to charge it.</summary>
internal sealed class FoundingFee(IGoldFeeCollector? gold, Func<long> createCost)
{
    public long Cost => Math.Max(0L, createCost());

    public async ValueTask<bool> TryPayAsync(ulong connectionId, long cost) =>
        cost == 0L || gold is null || await gold.TryChargeGoldAsync(connectionId, cost).ConfigureAwait(false);
}
