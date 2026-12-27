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

    /// <summary>Applicant character names.</summary>
    [SerializeOrder(0)]
    public string[] ApplicantNames { get; set; } = [];

    /// <summary>Applicant combat Power (SM, ADR-080).</summary>
    [SerializeOrder(1)]
    public ulong[] ApplicantPowers { get; set; } = [];

    /// <summary>Applicant class identifier bytes.</summary>
    [SerializeOrder(2)]
    public byte[] ApplicantClassIds { get; set; } = [];

    /// <summary>1 when the applicant is currently online, else 0.</summary>
    [SerializeOrder(3)]
    public byte[] ApplicantOnline { get; set; } = [];

    /// <summary>Unix timestamp in seconds when each application was submitted.</summary>
    [SerializeOrder(4)]
    public long[] AppliedUnixSeconds { get; set; } = [];
}
