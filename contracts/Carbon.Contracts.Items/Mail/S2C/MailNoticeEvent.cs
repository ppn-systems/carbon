// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Mail.S2C;

/// <summary>
/// The answer to a mail request, sent once the outcome is saved, or the push that a letter arrived (ADR-110). Every notice
/// carries the unread count.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class MailNoticeEvent : PacketBase<MailNoticeEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.MailNoticeEvent;

    /// <summary>The request answered.</summary>
    [SerializeOrder(0)]
    public MailRequestKind Request { get; set; }

    /// <summary>The outcome.</summary>
    [SerializeOrder(1)]
    public MailResultCode Result { get; set; }

    /// <summary>The letter, or 0.</summary>
    [SerializeOrder(2)]
    public ulong Id { get; set; }

    /// <summary>Unopened letters of the recipient.</summary>
    [SerializeOrder(3)]
    public ushort Unread { get; set; }
}
