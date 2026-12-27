// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Inventory.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Exchange.S2C;

/// <summary>
/// The whole state of a player-to-player trade as one participant sees it (ADR-059), sent to both players on every
/// change; a refused request comes back as <see cref="PlayerTradePhase.Closed"/> with the reason. The item lines of both
/// offers travel as parallel columns, mine first (<see cref="MyLineCount"/> lines), then the partner's; each line carries
/// the forge level, durability and enchant lines so the window can show the exact item that will change hands.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class PlayerTradeChangedEvent : PacketBase<PlayerTradeChangedEvent>, IPacketStaticOpcode
{
    /// <summary><see cref="TradeFlags"/>: my offer is locked.</summary>
    public const byte FlagMyLocked = 1;

    /// <summary><see cref="TradeFlags"/>: the partner's offer is locked.</summary>
    public const byte FlagTheirLocked = 2;

    /// <summary><see cref="TradeFlags"/>: I confirmed.</summary>
    public const byte FlagMyConfirmed = 4;

    /// <summary><see cref="TradeFlags"/>: the partner confirmed.</summary>
    public const byte FlagTheirConfirmed = 8;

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

    /// <summary>Lock and confirm flags (<see cref="FlagMyLocked"/> and friends).</summary>
    [SerializeOrder(7)]
    public byte TradeFlags { get; set; }

    /// <summary>Gold I offer.</summary>
    [SerializeOrder(8)]
    public long MyGold { get; set; }

    /// <summary>Gold the partner offers.</summary>
    [SerializeOrder(9)]
    public long TheirGold { get; set; }

    /// <summary>How many of the item lines are mine (the rest are the partner's).</summary>
    [SerializeOrder(10)]
    public byte MyLineCount { get; set; }

    /// <summary>Bag slot of each line in its owner's bag.</summary>
    [SerializeOrder(11)]
    public ushort[] BagSlots { get; set; } = [];

    /// <summary>Item id of each line.</summary>
    [SerializeOrder(12)]
    public ushort[] ItemIds { get; set; } = [];

    /// <summary>Units of each line.</summary>
    [SerializeOrder(13)]
    public ushort[] Quantities { get; set; } = [];

    /// <summary>Durability of each line.</summary>
    [SerializeOrder(14)]
    public float[] Durabilities { get; set; } = [];

    /// <summary>Forge level of each line.</summary>
    [SerializeOrder(15)]
    public byte[] UpgradeLevels { get; set; } = [];

    /// <summary>Packed enchant lines of each line (as <see cref="ListInventoryReply.EnchantLines"/>).</summary>
    [SerializeOrder(16)]
    public ulong[] EnchantLines { get; set; } = [];

    /// <summary>Enchant counter of each line (as <see cref="ListInventoryReply.EnchantCount"/>).</summary>
    [SerializeOrder(17)]
    public byte[] EnchantCounts { get; set; } = [];

    /// <summary>Socketed gems per line (ADR-093).</summary>
    [SerializeOrder(18)]
    public ushort[] Sockets { get; set; } = [];
}
