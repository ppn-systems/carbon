// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Economy;
using Carbon.Economy.Trading;

namespace Carbon.Application.World.Commerce;

/// <summary>A player standing at a trader, as <see cref="TraderReach"/> found them.</summary>
/// <remarks><c>PriceStage</c> is the stage the price bands read, the same for the quote and the purchase.</remarks>
internal readonly record struct TraderAtCounter(
    PlayerState Player,
    GameEconomy Economy,
    TraderIdentity Trader,
    ulong NetworkId,
    long DepartsAtUnixSeconds,
    ushort PriceStage);
