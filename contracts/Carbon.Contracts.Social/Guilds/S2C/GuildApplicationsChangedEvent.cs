// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.Guilds.S2C;

/// <summary>
/// Pending guild join applications pushed to guild officers and the leader (ADR-066).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class GuildApplicationsChangedEvent : PacketBase<GuildApplicationsChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.GuildApplicationsChangedEvent;

    /// <summary>The pending applications.</summary>
    [SerializeOrder(0)]
    public GuildApplicantWire[] Applicants { get; set; } = [];
}
