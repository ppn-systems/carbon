// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Social.GuildWars.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.GuildWars.C2S;

/// <summary>
/// One guild war request (ADR-097 D8): challenge, accept, decline, sign up or leave. The server answers with a
/// <see cref="GuildWarChangedEvent"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class GuildWarCommand : PacketBase<GuildWarCommand>, IPacketStaticOpcode, IPacketValidatable
{
    /// <summary>Longest guild tag.</summary>
    public const int MaxTargetTag = SocialLimits.MaxGuildTagLength;

    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.GuildWarCommand;

    /// <summary>What to do.</summary>
    [SerializeOrder(0)]
    public GuildWarAction Action { get; set; }

    /// <summary>The challenged guild's tag (challenge only).</summary>
    [SerializeOrder(1)]
    public string TargetTag { get; set; } = string.Empty;

    /// <inheritdoc/>
    public bool Validate([NotNullWhen(false)] out string? failureReason)
    {
        bool fits = WireBounds.Text(this.TargetTag, MaxTargetTag);
        failureReason = fits ? null : "GuildWarCommand is out of its bounds.";
        return fits;
    }
}
