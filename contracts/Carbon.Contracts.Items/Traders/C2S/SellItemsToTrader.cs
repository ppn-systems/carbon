// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Items.Traders.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Traders.C2S;

/// <summary>
/// Client confirms its sell basket at a nearby trader (ADR-025 D18): the bag lines to sell, each with the item the player
/// saw in it, plus the total gold the window showed. The server recomputes every price and sells all
/// lines or none. Answered with <see cref="TradeWithTraderReply"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class SellItemsToTrader : PacketBase<SellItemsToTrader>, IPacketStaticOpcode, IPacketValidatable
{
    /// <summary>Most lines one sale holds: every slot of the bag.</summary>
    public const int MaxItems = 36;

    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.SellItemsToTrader;

    /// <summary>Network id of the trader NPC.</summary>
    [SerializeOrder(0)]
    public ulong TraderNetworkId { get; set; }

    /// <summary>The bag lines sold.</summary>
    [SerializeOrder(1)]
    public BagItemWire[] Items { get; set; } = [];

    /// <summary>Total gold the window showed; a different server total refuses the batch.</summary>
    [SerializeOrder(2)]
    public long ExpectedGold { get; set; }

    /// <inheritdoc/>
    public bool Validate([NotNullWhen(false)] out string? failureReason)
    {
        bool fits = WireBounds.Rows(this.Items, MaxItems);
        failureReason = fits ? null : "SellItemsToTrader is out of its bounds.";
        return fits;
    }
}
