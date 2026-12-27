// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Social.Guilds.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.Guilds.C2S;

/// <summary>
/// Founds a guild, which costs gold; the founder leads it (ADR-060). The server checks the sender's rank, answers a
/// refusal with a system notice and pushes what changed to who sees it (<see cref="GuildChangedEvent"/>,
/// <see cref="GuildApplicationsChangedEvent"/>).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class FoundGuild : PacketBase<FoundGuild>, IPacketStaticOpcode, IPacketValidatable
{
    /// <summary>Longest <see cref="GuildName"/>.</summary>
    public const int MaxGuildName = SocialLimits.MaxGuildNameLength;

    /// <summary>Longest <see cref="GuildTag"/>.</summary>
    public const int MaxGuildTag = SocialLimits.MaxGuildTagLength;

    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.FoundGuild;

    /// <summary>The new guild's name.</summary>
    [SerializeOrder(0)]
    public string GuildName { get; set; } = string.Empty;

    /// <summary>The new guild's tag.</summary>
    [SerializeOrder(1)]
    public string GuildTag { get; set; } = string.Empty;

    /// <inheritdoc/>
    public bool Validate([NotNullWhen(false)] out string? failureReason)
    {
        bool fits = WireBounds.Text(this.GuildName, MaxGuildName)
            && WireBounds.Text(this.GuildTag, MaxGuildTag);
        failureReason = fits ? null : "FoundGuild is out of its bounds.";
        return fits;
    }
}
