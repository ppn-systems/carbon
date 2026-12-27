// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Items.Traders.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Traders.C2S;

/// <summary>
/// Client confirms its buy cart at a nearby trader (ADR-025 D18): the stock lines to buy, priced in restock epoch <see cref="Epoch"/> for the total <see cref="ExpectedGold"/>. The
/// server recomputes every price and buys all lines or none. Answered with <see cref="TradeWithTraderReply"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class BuyItemsFromTrader : PacketBase<BuyItemsFromTrader>, IPacketStaticOpcode, IPacketValidatable
{
    /// <summary>Most lines one cart holds.</summary>
    public const int MaxPurchases = 16;

    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.BuyItemsFromTrader;

    /// <summary>Network id of the trader NPC.</summary>
    [SerializeOrder(0)]
    public ulong TraderNetworkId { get; set; }

    /// <summary>Restock epoch of the stock the player is looking at.</summary>
    [SerializeOrder(1)]
    public long Epoch { get; set; }

    /// <summary>The stock lines bought.</summary>
    [SerializeOrder(2)]
    public StockPurchaseWire[] Purchases { get; set; } = [];

    /// <summary>Total gold the window showed; a different server total refuses the batch.</summary>
    [SerializeOrder(3)]
    public long ExpectedGold { get; set; }

    /// <inheritdoc/>
    public bool Validate([NotNullWhen(false)] out string? failureReason)
    {
        bool fits = WireBounds.Rows(this.Purchases, MaxPurchases);
        failureReason = fits ? null : "BuyItemsFromTrader is out of its bounds.";
        return fits;
    }
}
