// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Identity.Characters.C2S;

/// <summary>
/// Client request of a local world's owner to take the hero out of the world and stay connected, to play another
/// (ADR-204 D3). The hero is saved as on leaving. Server responds with <see cref="MutationResult"/>:
/// <see cref="OpStatus.Ok"/>; <see cref="OpStatus.Conflict"/> in a fight; <see cref="OpStatus.OutOfRange"/> in a rift or
/// the tower; <see cref="OpStatus.Forbidden"/> while others are in the world, on a server and for a guest;
/// <see cref="OpStatus.NotFound"/> when no hero plays.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class LeaveHero : PacketBase<LeaveHero>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => IdentityOpCode.LeaveHero;
}
