// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Traders.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;
using Nalix.Codec.Serialization;

namespace Carbon.Contracts.Items.Traders.S2C;

/// <summary>
/// A trader's stock for one player (ADR-025), the seconds until the server restocks, and what the trader pays for
/// the items the player carries. Sent on <see cref="OpenTrader"/> and after every purchase or sale.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class OpenTraderReply : PacketBase<OpenTraderReply>, IPacketStaticOpcode
{
    // A row in pooled memory is written without a copy only once its formatters are known.
    static OpenTraderReply()
    {
        FormatterProvider.RegisterAllFormatters<TraderOfferWire>();
        FormatterProvider.RegisterAllFormatters<TraderPriceWire>();
    }

    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.OpenTraderReply;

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

    /// <summary>The stock slots.</summary>
    [SerializeOrder(4)]
    public ReadOnlyMemory<TraderOfferWire> Offers { get; set; }

    /// <summary>What the trader pays for the items the player carries that it buys.</summary>
    [SerializeOrder(5)]
    public ReadOnlyMemory<TraderPriceWire> SellPrices { get; set; }

    /// <summary>Whether this trader also repairs gear at its forge (blacksmith).</summary>
    [SerializeOrder(6)]
    public bool CanRepair { get; set; }

    /// <summary>Whether purchases here cost diamonds, not gold (ADR-080).</summary>
    [SerializeOrder(7)]
    public bool UsesDiamonds { get; set; }
}
