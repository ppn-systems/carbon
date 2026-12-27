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
/// One guild action (ADR-060): create, invite, leave, kick, promote, demote, hand over the lead or disband. The server
/// checks the sender's rank, answers refusals with system notices and pushes a fresh <see cref="GuildChangedEvent"/> to
/// every online member after a change.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class GuildCommand : PacketBase<GuildCommand>, IPacketStaticOpcode, IPacketValidatable
{
    /// <summary>Longest character name.</summary>
    public const int MaxTargetName = ChatLimits.MaxNameLength;

    /// <summary>Longest guild name.</summary>
    public const int MaxGuildName = SocialLimits.MaxGuildNameLength;

    /// <summary>Longest guild tag.</summary>
    public const int MaxGuildTag = SocialLimits.MaxGuildTagLength;

    /// <summary>Longest notice.</summary>
    public const int MaxNotice = SocialLimits.MaxGuildNoticeLength;

    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.GuildCommand;

    /// <summary>What to do.</summary>
    [SerializeOrder(0)]
    public GuildAction Action { get; set; }

    /// <summary>The member or invitee the action applies to (empty for create, leave and disband).</summary>
    [SerializeOrder(1)]
    public string TargetName { get; set; } = string.Empty;

    /// <summary>The new guild's name (create only).</summary>
    [SerializeOrder(2)]
    public string GuildName { get; set; } = string.Empty;

    /// <summary>The new guild's tag (create only) or target guild tag (apply / cancel application).</summary>
    [SerializeOrder(3)]
    public string GuildTag { get; set; } = string.Empty;

    /// <summary>Guild notice / MOTD text (<see cref="GuildAction.SetNotice"/> only).</summary>
    [SerializeOrder(4)]
    public string Notice { get; set; } = string.Empty;

    /// <inheritdoc/>
    public bool Validate([NotNullWhen(false)] out string? failureReason)
    {
        bool fits = WireBounds.Text(this.TargetName, MaxTargetName)
            && WireBounds.Text(this.GuildName, MaxGuildName)
            && WireBounds.Text(this.GuildTag, MaxGuildTag)
            && WireBounds.Text(this.Notice, MaxNotice);
        failureReason = fits ? null : "GuildCommand is out of its bounds.";
        return fits;
    }
}
