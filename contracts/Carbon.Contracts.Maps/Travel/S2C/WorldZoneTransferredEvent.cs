// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Worlds;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Maps.Travel.S2C;

/// <summary>
/// Server pushes a world-zone transition to the client so it can hot-swap terrain, entities, and atmosphere (ADR-050).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class WorldZoneTransferredEvent : PacketBase<WorldZoneTransferredEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => MapOpCode.WorldZoneTransferredEvent;

    /// <summary>Authoritative network entity identifier in the destination world.</summary>
    [SerializeOrder(0)]
    public ulong PlayerNetworkId { get; set; }

    /// <summary>Destination world identifier (e.g. <c>"skyhaven"</c>, <c>"overworld"</c>).</summary>
    [SerializeOrder(1)]
    public string WorldId { get; set; } = string.Empty;

    /// <summary>Ruleset kind for the destination world.</summary>
    [SerializeOrder(2)]
    public WorldKind WorldKind { get; set; }

    /// <summary>Terrain generator key (<c>"skyhaven"</c> or <c>"procedural"</c>).</summary>
    [SerializeOrder(3)]
    public string GeneratorKind { get; set; } = string.Empty;

    /// <summary>Deterministic world generation seed.</summary>
    [SerializeOrder(4)]
    public ulong WorldSeed { get; set; }

    /// <summary>Physical tile dimension in world units.</summary>
    [SerializeOrder(5)]
    public float TileSize { get; set; }

    /// <summary>Macro terrain noise frequency.</summary>
    [SerializeOrder(6)]
    public float Frequency { get; set; }

    /// <summary>Arrival world X position.</summary>
    [SerializeOrder(7)]
    public float PositionX { get; set; }

    /// <summary>Arrival world Y position.</summary>
    [SerializeOrder(8)]
    public float PositionY { get; set; }

    /// <summary>Authoritative server tick in the destination world.</summary>
    [SerializeOrder(9)]
    public ulong ServerTick { get; set; }
}
