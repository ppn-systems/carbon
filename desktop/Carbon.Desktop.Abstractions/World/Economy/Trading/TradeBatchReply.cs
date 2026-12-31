// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Traders;

namespace Carbon.Desktop.Abstractions.World.Economy.Trading;

/// <summary>The server's answer to a committed basket or cart (<c>TradeWithTraderReply</c>, ADR-025 D19).</summary>
/// <param name="TraderNetworkId">Trader NPC network id.</param>
/// <param name="Kind">Direction of the committed batch (<see cref="TradeBatchKind"/>).</param>
/// <param name="Status">Wire status; <see cref="OpStatus.Ok"/> when every line was applied.</param>
/// <param name="Error">Why it was refused.</param>
/// <param name="Line">Index of the failing line, or 255.</param>
public readonly record struct TradeBatchReply(ulong TraderNetworkId, TradeBatchKind Kind, OpStatus Status, TradeBatchError Error, byte Line)
{
    /// <summary>Gets whether every line was applied.</summary>
    public bool IsOk => this.Status == OpStatus.Ok;
}
