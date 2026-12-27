// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Mail.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Mail.C2S;

/// <summary>
/// Client takes the gold and items of a letter (ADR-110). Answered with one <see cref="MailNoticeEvent"/> once it is saved.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ClaimMail : PacketBase<ClaimMail>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.ClaimMail;

    /// <summary>The letter.</summary>
    [SerializeOrder(0)]
    public ulong MailId { get; set; }
}
