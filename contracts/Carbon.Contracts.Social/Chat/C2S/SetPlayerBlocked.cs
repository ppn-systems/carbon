// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Social.Notices;
using Carbon.Contracts.Social.Notices.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.Chat.C2S;

/// <summary>
/// Blocks or unblocks a player by character name (<c>/block</c>, <c>/unblock</c>, ADR-058). A blocked player's World,
/// Nearby and Whisper lines never reach the blocker. The list is saved with the character. The server answers with a
/// <see cref="SystemNoticeEvent"/> (<see cref="SystemNoticeKind.Blocked"/>, <see cref="SystemNoticeKind.Unblocked"/> or
/// <see cref="SystemNoticeKind.PlayerNotFound"/>).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class SetPlayerBlocked : PacketBase<SetPlayerBlocked>, IPacketStaticOpcode, IPacketValidatable
{
    /// <summary>Longest character name.</summary>
    public const int MaxTargetName = ChatLimits.MaxNameLength;

    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.SetPlayerBlocked;

    /// <summary>Character name to block or unblock.</summary>
    [SerializeOrder(0)]
    public string TargetName { get; set; } = string.Empty;

    /// <summary><see langword="true"/> to block, <see langword="false"/> to unblock.</summary>
    [SerializeOrder(1)]
    public bool Block { get; set; }

    /// <inheritdoc/>
    public bool Validate([NotNullWhen(false)] out string? failureReason)
    {
        bool fits = WireBounds.Text(this.TargetName, MaxTargetName);
        failureReason = fits ? null : "SetPlayerBlocked is out of its bounds.";
        return fits;
    }
}
