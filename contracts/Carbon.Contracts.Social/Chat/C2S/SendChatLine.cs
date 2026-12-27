// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Common.Wire;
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
public sealed partial class SendChatLine : PacketBase<SendChatLine>, IPacketStaticOpcode, IPacketValidatable
{
    /// <summary>Longest name whispered to.</summary>
    public const int MaxTargetName = ChatLimits.MaxNameLength;

    /// <summary>Longest line.</summary>
    public const int MaxText = ChatLimits.MaxTextLength;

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

    /// <inheritdoc/>
    public bool Validate([NotNullWhen(false)] out string? failureReason)
    {
        bool fits = WireBounds.Text(this.TargetName, MaxTargetName)
            && WireBounds.Text(this.Text, MaxText);
        failureReason = fits ? null : "SendChatLine is out of its bounds.";
        return fits;
    }
}
