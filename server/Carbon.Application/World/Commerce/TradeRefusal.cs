// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce.Trading;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Traders;

namespace Carbon.Application.World.Commerce;

/// <summary>The answer to a refused basket or cart.</summary>
internal static class TradeRefusal
{
    public static WorldMutationOutcome Of(OpStatus status, TradeBatchError error, int line = -1) =>
        new(status, new TraderBatchReceipt(error, line is >= 0 and < byte.MaxValue ? (byte)line : byte.MaxValue).Pack());
}
