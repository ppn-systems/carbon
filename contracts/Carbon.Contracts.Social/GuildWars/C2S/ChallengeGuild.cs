// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Social.GuildWars.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.GuildWars.C2S;

/// <summary>
/// Challenges another guild to a war; leader and officers (ADR-097). The server answers with a
/// <see cref="GuildWarChangedEvent"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ChallengeGuild : PacketBase<ChallengeGuild>, IPacketStaticOpcode, IPacketValidatable
{
    /// <summary>Longest <see cref="TargetTag"/>.</summary>
    public const int MaxTargetTag = SocialLimits.MaxGuildTagLength;

    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.ChallengeGuild;

    /// <summary>The challenged guild's tag.</summary>
    [SerializeOrder(0)]
    public string TargetTag { get; set; } = string.Empty;

    /// <inheritdoc/>
    public bool Validate([NotNullWhen(false)] out string? failureReason)
    {
        bool fits = WireBounds.Text(this.TargetTag, MaxTargetTag);
        failureReason = fits ? null : "ChallengeGuild is out of its bounds.";
        return fits;
    }
}
