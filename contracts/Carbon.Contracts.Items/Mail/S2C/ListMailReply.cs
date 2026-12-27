// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Mail.S2C;

/// <summary>
/// One page of the recipient's inbox, newest first, and the postage terms (ADR-110 D3).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ListMailReply : PacketBase<ListMailReply>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.ListMailReply;

    /// <summary>Page shown, from 0.</summary>
    [SerializeOrder(0)]
    public ushort Page { get; set; }

    /// <summary>Letters in the inbox.</summary>
    [SerializeOrder(1)]
    public ushort Total { get; set; }

    /// <summary>Unopened letters.</summary>
    [SerializeOrder(2)]
    public ushort Unread { get; set; }

    /// <summary>Postage of a letter.</summary>
    [SerializeOrder(3)]
    public long Postage { get; set; }

    /// <summary>Extra postage of each attached stack.</summary>
    [SerializeOrder(4)]
    public long PostagePerItem { get; set; }

    /// <summary>Extra postage in percent of the attached gold.</summary>
    [SerializeOrder(5)]
    public byte GoldPercent { get; set; }

    /// <summary>Most gold one letter carries.</summary>
    [SerializeOrder(6)]
    public long MaxGold { get; set; }

    /// <summary>The letters of the page, newest first.</summary>
    [SerializeOrder(7)]
    public MailLetterWire[] Letters { get; set; } = [];
}
