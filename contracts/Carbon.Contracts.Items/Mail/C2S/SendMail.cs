// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Mail.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Mail.C2S;

/// <summary>Sends a letter from a mailbox (ADR-110 D2). Answered by a <see cref="MailNoticeEvent"/> once saved.</summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class SendMail : PacketBase<SendMail>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.SendMail;

    /// <summary>Character name of the recipient.</summary>
    [SerializeOrder(0)]
    public string Recipient { get; set; } = string.Empty;

    /// <summary>Message; may be empty.</summary>
    [SerializeOrder(1)]
    public string Text { get; set; } = string.Empty;

    /// <summary>Gold attached.</summary>
    [SerializeOrder(2)]
    public long Gold { get; set; }

    /// <summary>Bag slot of each attached stack.</summary>
    [SerializeOrder(3)]
    public ushort[] BagSlots { get; set; } = [];

    /// <summary>Item the player saw in each slot.</summary>
    [SerializeOrder(4)]
    public ushort[] ItemIds { get; set; } = [];

    /// <summary>Quantity the player saw in each slot.</summary>
    [SerializeOrder(5)]
    public int[] Quantities { get; set; } = [];
}
