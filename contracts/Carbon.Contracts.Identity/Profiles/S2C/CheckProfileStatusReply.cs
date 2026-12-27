// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Identity.Profiles.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Identity.Profiles.S2C;

/// <summary>
/// Server reply to <see cref="CheckProfileStatus"/> (ADR-075) carrying profile availability
/// and public default world spawn parameters.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class CheckProfileStatusReply : PacketBase<CheckProfileStatusReply>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => IdentityOpCode.CheckProfileStatusReply;

    /// <summary>Availability of the requested profile name.</summary>
    [SerializeOrder(0)]
    public ProfileAvailability Availability { get; set; }

    /// <summary>Deterministic world seed of the default entry zone.</summary>
    [SerializeOrder(1)]
    public ulong WorldSeed { get; set; }

    /// <summary>Tile size in world units.</summary>
    [SerializeOrder(2)]
    public float TileSize { get; set; }

    /// <summary>Macro terrain frequency.</summary>
    [SerializeOrder(3)]
    public float Frequency { get; set; }

    /// <summary>Public starter spawn X coordinate.</summary>
    [SerializeOrder(4)]
    public float SpawnX { get; set; }

    /// <summary>Public starter spawn Y coordinate.</summary>
    [SerializeOrder(5)]
    public float SpawnY { get; set; }
}
