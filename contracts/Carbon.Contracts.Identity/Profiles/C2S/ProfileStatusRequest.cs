// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Identity.Profiles.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Identity.Profiles.C2S;

/// <summary>
/// Pre-authentication query asking whether a unified profile name is free, registered, or online (ADR-075).
/// Server responds with <see cref="ProfileStatusReply"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ProfileStatusRequest : PacketBase<ProfileStatusRequest>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => IdentityOpCode.ProfileStatusRequest;

    /// <summary>Candidate hero/account name configured in the local client profile.</summary>
    [SerializeOrder(0)]
    public string ProfileName { get; set; } = string.Empty;

    /// <summary>Client protocol version (<see cref="WireProtocol.Version"/>).</summary>
    [SerializeOrder(1)]
    public ushort ClientProtocolVersion { get; set; } = WireProtocol.Version;
}
