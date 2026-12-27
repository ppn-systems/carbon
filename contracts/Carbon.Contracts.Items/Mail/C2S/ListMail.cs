// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Mail.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Mail.C2S;

/// <summary>
/// Asks for the unread count from anywhere, or for a page of the inbox at a mailbox (ADR-110 D1). Answered by a
/// <see cref="ListMailReply"/>, or by a <see cref="MailNoticeEvent"/> for a count and for a refusal.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ListMail : PacketBase<ListMail>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.ListMail;

    /// <summary>Whether the inbox page is wanted; otherwise only the unread count.</summary>
    [SerializeOrder(0)]
    public bool Open { get; set; }

    /// <summary>Page wanted, from 0.</summary>
    [SerializeOrder(1)]
    public ushort Page { get; set; }
}
