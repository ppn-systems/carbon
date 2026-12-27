// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Exchange.C2S;

/// <summary>
/// Client replaces its whole offer in an open trade (ADR-059): up to <see cref="MaxLines"/> bag lines and a gold amount.
/// Nothing moves yet: the lines name bag slots, and the bag is frozen until the trade ends. Any change clears both locks
/// and confirmations and raises the trade's revision.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class SetPlayerTradeOffer : PacketBase<SetPlayerTradeOffer>, IPacketStaticOpcode
{
    /// <summary>Most lines one side may offer.</summary>
    public const int MaxLines = 9;

    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.SetPlayerTradeOffer;

    /// <summary>The trade the offer belongs to.</summary>
    [SerializeOrder(0)]
    public uint SessionId { get; set; }

    /// <summary>Gold offered (<c>0..balance</c>).</summary>
    [SerializeOrder(1)]
    public long Gold { get; set; }

    /// <summary>Bag slot per line (bag slots only; worn equipment is never offered).</summary>
    [SerializeOrder(2)]
    public ushort[] BagSlots { get; set; } = [];

    /// <summary>Item the player saw in each slot; a different item refuses the offer.</summary>
    [SerializeOrder(3)]
    public ushort[] ItemIds { get; set; } = [];

    /// <summary>Units offered per line (<c>1..slot quantity</c>).</summary>
    [SerializeOrder(4)]
    public ushort[] Quantities { get; set; } = [];
}
