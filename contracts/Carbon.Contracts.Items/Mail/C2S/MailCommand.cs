// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Mail.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Mail.C2S;

/// <summary>Claims, deletes or marks one letter read (ADR-110). Answered by a <see cref="MailNoticeEvent"/>.</summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class MailCommand : PacketBase<MailCommand>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.MailCommand;

    /// <summary>Claim, Delete or Read.</summary>
    [SerializeOrder(0)]
    public MailRequestKind Action { get; set; }

    /// <summary>The letter.</summary>
    [SerializeOrder(1)]
    public ulong Id { get; set; }
}
