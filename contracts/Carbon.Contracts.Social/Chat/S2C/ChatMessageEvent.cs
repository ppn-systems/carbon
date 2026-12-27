// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.Chat.S2C;

/// <summary>
/// One cleaned chat line delivered to a recipient (ADR-058). A whisper also comes back to its sender with
/// <see cref="IsOutgoing"/> set and the recipient's name in <see cref="SenderName"/>, so the sender sees it only once the
/// server routed it.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ChatMessageEvent : PacketBase<ChatMessageEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.ChatMessageEvent;

    /// <summary>Channel of the line.</summary>
    [SerializeOrder(0)]
    public ChatChannel Channel { get; set; }

    /// <summary>Sender's entity network id (0 when the sender is not in a world).</summary>
    [SerializeOrder(1)]
    public ulong SenderId { get; set; }

    /// <summary>Sender's character name; for an outgoing whisper, the recipient's.</summary>
    [SerializeOrder(2)]
    public string SenderName { get; set; } = string.Empty;

    /// <summary>The cleaned, masked line.</summary>
    [SerializeOrder(3)]
    public string Text { get; set; } = string.Empty;

    /// <summary>World tick when the server routed the line.</summary>
    [SerializeOrder(4)]
    public ulong ServerTick { get; set; }

    /// <summary><see langword="true"/> on the copy of a whisper sent back to its sender.</summary>
    [SerializeOrder(5)]
    public bool IsOutgoing { get; set; }
}
