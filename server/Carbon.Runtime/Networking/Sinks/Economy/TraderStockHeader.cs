// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Traders;

namespace Carbon.Runtime.Networking.Sinks.Economy;

/// <summary>What a trader's reply says beside its rows, copied from the stock when the reply is queued.</summary>
internal readonly record struct TraderStockHeader(
    ulong TraderNetworkId,
    TraderKind Kind,
    long Epoch,
    int SecondsUntilRestock,
    bool CanRepair,
    bool UsesDiamonds);
