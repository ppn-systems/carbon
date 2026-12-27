// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Notices.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.Notices.C2S;

/// <summary>
/// The player clicked Accept or Decline on a <see cref="SystemNoticeEvent"/> that offered a choice (ADR-058). The server
/// hands the answer to the feature that made the offer; an expired or unknown offer answers
/// <see cref="SystemNoticeKind.OfferExpired"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class AnswerSystemNotice : PacketBase<AnswerSystemNotice>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.AnswerSystemNotice;

    /// <summary>The offer's <see cref="SystemNoticeEvent.NoticeId"/>.</summary>
    [SerializeOrder(0)]
    public uint NoticeId { get; set; }

    /// <summary><see langword="true"/> for Accept, <see langword="false"/> for Decline.</summary>
    [SerializeOrder(1)]
    public bool Accept { get; set; }
}
