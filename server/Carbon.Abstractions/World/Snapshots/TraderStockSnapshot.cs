// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Traders;

namespace Carbon.Abstractions.World.Snapshots;

/// <summary>A trader's stock as one player sees it (mirrors the <c>TraderStockChangedEvent</c> packet, ADR-025).</summary>
/// <param name="TraderNetworkId">Trader NPC network id.</param>
/// <param name="Kind">Trader kind (<see cref="TraderKind"/>).</param>
/// <param name="Epoch">Restock epoch.</param>
/// <param name="SecondsUntilRestock">Seconds until the next restock.</param>
/// <param name="ItemIds">Item per stock slot.</param>
/// <param name="UnitPrices">Gold per unit per stock slot.</param>
/// <param name="Stocked">Units stocked per slot.</param>
/// <param name="Remaining">Units left per slot.</param>
/// <param name="SellItemIds">Items the player carries that the trader buys.</param>
/// <param name="SellPrices">Gold per unit the trader pays.</param>
/// <param name="CanRepair">Whether the trader repairs gear.</param>
/// <param name="Currency">Currency kind accepted by this trader (<c>1</c> = Gold, <c>2</c> = Diamond).</param>
public readonly record struct TraderStockSnapshot(
    ulong TraderNetworkId,
    TraderKind Kind,
    long Epoch,
    int SecondsUntilRestock,
    ReadOnlyMemory<ushort> ItemIds,
    ReadOnlyMemory<int> UnitPrices,
    ReadOnlyMemory<ushort> Stocked,
    ReadOnlyMemory<ushort> Remaining,
    ReadOnlyMemory<ushort> SellItemIds,
    ReadOnlyMemory<int> SellPrices,
    bool CanRepair,
    byte Currency = 1);
