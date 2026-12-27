// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.Notices.S2C;

/// <summary>
/// One system line (ADR-058): level ups, bosses nearby, announcements, chat refusals and offers from other features.
/// The client localizes it from <see cref="Kind"/> and <see cref="Args"/>. A non-zero <see cref="NoticeId"/> makes the
/// line show Accept and Decline, answered with <see cref="AnswerSystemNotice"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class SystemNoticeEvent : PacketBase<SystemNoticeEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.SystemNoticeEvent;

    /// <summary>What the line says.</summary>
    [SerializeOrder(0)]
    public SystemNoticeKind Kind { get; set; }

    /// <summary>Arguments of the localized text (at most <see cref="ChatLimits.MaxNoticeArgs"/>).</summary>
    [SerializeOrder(1)]
    public string[] Args { get; set; } = [];

    /// <summary>Offer id to answer with Accept/Decline; 0 when the line offers no choice.</summary>
    [SerializeOrder(2)]
    public uint NoticeId { get; set; }

    /// <summary>World tick when the server sent the line.</summary>
    [SerializeOrder(3)]
    public ulong ServerTick { get; set; }
}
