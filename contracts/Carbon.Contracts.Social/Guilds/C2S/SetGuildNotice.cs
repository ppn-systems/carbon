// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Social.Guilds.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.Guilds.C2S;

/// <summary>
/// Changes the guild notice; leader and officers (ADR-066). The server checks the sender's rank, answers a refusal with
/// a system notice and pushes what changed to who sees it (<see cref="GuildChangedEvent"/>,
/// <see cref="GuildApplicationsChangedEvent"/>).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class SetGuildNotice : PacketBase<SetGuildNotice>, IPacketStaticOpcode, IPacketValidatable
{
    /// <summary>Longest <see cref="Notice"/>.</summary>
    public const int MaxNotice = SocialLimits.MaxGuildNoticeLength;

    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.SetGuildNotice;

    /// <summary>The new notice; empty clears it.</summary>
    [SerializeOrder(0)]
    public string Notice { get; set; } = string.Empty;

    /// <inheritdoc/>
    public bool Validate([NotNullWhen(false)] out string? failureReason)
    {
        bool fits = WireBounds.Text(this.Notice, MaxNotice);
        failureReason = fits ? null : "SetGuildNotice is out of its bounds.";
        return fits;
    }
}
