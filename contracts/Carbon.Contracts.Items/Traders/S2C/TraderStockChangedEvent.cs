// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Traders.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Traders.S2C;

/// <summary>
/// A trader's stock for one player (ADR-025): parallel arrays of item, unit price (gold, for this player's level), units
/// stocked this epoch and units left; the seconds until the server restocks; and the gold the trader pays for each item
/// the player carries. Sent on <see cref="OpenTrader"/> and after every purchase or sale.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class TraderStockChangedEvent : PacketBase<TraderStockChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.TraderStockChangedEvent;

    /// <summary>Network id of the trader NPC.</summary>
    [SerializeOrder(0)]
    public ulong TraderNetworkId { get; set; }

    /// <summary>Trader kind (<see cref="TraderKind"/>).</summary>
    [SerializeOrder(1)]
    public TraderKind Kind { get; set; }

    /// <summary>Restock epoch the stock and prices belong to (echoed in <see cref="BuyItemsFromTrader.Epoch"/>).</summary>
    [SerializeOrder(2)]
    public long Epoch { get; set; }

    /// <summary>Seconds until the server restocks.</summary>
    [SerializeOrder(3)]
    public int SecondsUntilRestock { get; set; }

    /// <summary>Item id per stock slot.</summary>
    [SerializeOrder(4)]
    public ReadOnlyMemory<ushort> ItemIds { get; set; }

    /// <summary>Gold per unit per stock slot.</summary>
    [SerializeOrder(5)]
    public ReadOnlyMemory<int> UnitPrices { get; set; }

    /// <summary>Units stocked this epoch per stock slot.</summary>
    [SerializeOrder(6)]
    public ReadOnlyMemory<ushort> Stocked { get; set; }

    /// <summary>Units still for sale per stock slot.</summary>
    [SerializeOrder(7)]
    public ReadOnlyMemory<ushort> Remaining { get; set; }

    /// <summary>Items the player carries that the trader buys.</summary>
    [SerializeOrder(8)]
    public ReadOnlyMemory<ushort> SellItemIds { get; set; }

    /// <summary>Gold the trader pays per unit of <see cref="SellItemIds"/>.</summary>
    [SerializeOrder(9)]
    public ReadOnlyMemory<int> SellPrices { get; set; }

    /// <summary>Whether this trader also repairs gear at its forge (blacksmith).</summary>
    [SerializeOrder(10)]
    public bool CanRepair { get; set; }

    /// <summary>Currency kind (<c>1</c>=Gold, <c>2</c>=Diamond) used for this trader's purchases (ADR-080).</summary>
    [SerializeOrder(11)]
    public byte Currency { get; set; }
}
