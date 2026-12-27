// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Exchange.S2C;

/// <summary>
/// The whole state of a player-to-player trade as one participant sees it (ADR-059), sent to both players on every
/// change; a refused request comes back as <see cref="PlayerTradePhase.Closed"/> with the reason. Each line carries
/// the whole stack, so the window can show the exact item that will change hands.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class PlayerTradeChangedEvent : PacketBase<PlayerTradeChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.PlayerTradeChangedEvent;

    /// <summary>The trade (0 for a request refused before one existed).</summary>
    [SerializeOrder(0)]
    public uint SessionId { get; set; }

    /// <summary>Where the trade stands.</summary>
    [SerializeOrder(1)]
    public PlayerTradePhase Phase { get; set; }

    /// <summary>How it ended (<see cref="PlayerTradeResult.None"/> while it runs).</summary>
    [SerializeOrder(2)]
    public PlayerTradeResult Result { get; set; }

    /// <summary>Network id of the other player.</summary>
    [SerializeOrder(3)]
    public ulong PartnerNetworkId { get; set; }

    /// <summary>Character name of the other player.</summary>
    [SerializeOrder(4)]
    public string PartnerName { get; set; } = string.Empty;

    /// <summary>Offer revision; raised by every offer change. Lock and Confirm must name it.</summary>
    [SerializeOrder(5)]
    public uint Revision { get; set; }

    /// <summary>Milliseconds until Confirm opens (only while <see cref="PlayerTradePhase.Locked"/>).</summary>
    [SerializeOrder(6)]
    public ushort ConfirmCountdownMs { get; set; }

    /// <summary>Who has locked and confirmed.</summary>
    [SerializeOrder(7)]
    public TradeConsent Consent { get; set; }

    /// <summary>Gold I offer.</summary>
    [SerializeOrder(8)]
    public long MyGold { get; set; }

    /// <summary>Gold the partner offers.</summary>
    [SerializeOrder(9)]
    public long TheirGold { get; set; }

    /// <summary>The item lines of my offer.</summary>
    [SerializeOrder(10)]
    public TradeLineWire[] MyLines { get; set; } = [];

    /// <summary>The item lines of the partner's offer.</summary>
    [SerializeOrder(11)]
    public TradeLineWire[] TheirLines { get; set; } = [];
}
