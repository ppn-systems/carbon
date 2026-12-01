// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.C2S;

/// <summary>
/// Blocks or unblocks a player by character name (<c>/block</c>, <c>/unblock</c>, ADR-058). A blocked player's World,
/// Nearby and Whisper lines never reach the blocker. The list is saved with the character. The server answers with a
/// <see cref="S2C.SystemNotice"/> (<see cref="SystemNoticeKind.Blocked"/>, <see cref="SystemNoticeKind.Unblocked"/> or
/// <see cref="SystemNoticeKind.PlayerNotFound"/>).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ChatBlockRequest : PacketBase<ChatBlockRequest>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.ChatBlock;

    /// <summary>Character name to block or unblock.</summary>
    [SerializeOrder(0)]
    public string TargetName { get; set; } = string.Empty;

    /// <summary><see langword="true"/> to block, <see langword="false"/> to unblock.</summary>
    [SerializeOrder(1)]
    public bool Block { get; set; }
}
