// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Mail.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Mail.C2S;

/// <summary>
/// Client marks a letter read (ADR-110). Answered with one <see cref="MailNoticeEvent"/> once it is saved.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class MarkMailRead : PacketBase<MarkMailRead>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.MarkMailRead;

    /// <summary>The letter.</summary>
    [SerializeOrder(0)]
    public ulong MailId { get; set; }
}
