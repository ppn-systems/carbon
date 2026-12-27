// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Guilds.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.Guilds.C2S;

/// <summary>
/// Takes a pending applicant into the guild; leader and officers (ADR-066). The server checks the sender's rank,
/// answers a refusal with a system notice and pushes what changed to who sees it (<see cref="GuildChangedEvent"/>,
/// <see cref="GuildApplicationsChangedEvent"/>).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class AcceptGuildApplication : PacketBase<AcceptGuildApplication>, IPacketStaticOpcode, IPacketValidatable
{
    /// <summary>Longest <see cref="TargetName"/>.</summary>
    public const int MaxTargetName = ChatLimits.MaxNameLength;

    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.AcceptGuildApplication;

    /// <summary>The applicant's character name.</summary>
    [SerializeOrder(0)]
    public string TargetName { get; set; } = string.Empty;

    /// <inheritdoc/>
    public bool Validate([NotNullWhen(false)] out string? failureReason)
    {
        bool fits = WireBounds.Text(this.TargetName, MaxTargetName);
        failureReason = fits ? null : "AcceptGuildApplication is out of its bounds.";
        return fits;
    }
}
