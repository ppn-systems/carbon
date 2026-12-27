// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Notices.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.Chat.C2S;

/// <summary>
/// One chat line from the player (ADR-058). The server cleans it (control characters out, at most
/// <see cref="ChatLimits.MaxTextLength"/> characters), applies the rate limit and the block lists, and routes it; it never
/// echoes the packet back as-is. Refusals come back as a <see cref="SystemNoticeEvent"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class SendChatLine : PacketBase<SendChatLine>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.SendChatLine;

    /// <summary>Channel to send on (<see cref="ChatChannel.System"/> is refused).</summary>
    [SerializeOrder(0)]
    public ChatChannel Channel { get; set; }

    /// <summary>Whisper target's character name; empty on every other channel.</summary>
    [SerializeOrder(1)]
    public string TargetName { get; set; } = string.Empty;

    /// <summary>The line as typed.</summary>
    [SerializeOrder(2)]
    public string Text { get; set; } = string.Empty;
}
