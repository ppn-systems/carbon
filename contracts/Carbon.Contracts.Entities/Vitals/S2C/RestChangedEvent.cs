// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Entities.Vitals.S2C;

/// <summary>
/// How a player rests, and in which bed (ADR-206 D4). Sent when either changes, to that player and everyone who knows
/// them, and to an observer whose view a resting player enters, after the spawn. Nothing answers it.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class RestChangedEvent : PacketBase<RestChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => EntityOpCode.RestChangedEvent;

    /// <summary>Gets or sets the network entity id of the player.</summary>
    [SerializeOrder(0)]
    public ulong NetworkId { get; set; }

    /// <summary>Gets or sets how the player rests; <see cref="RestMode.None"/> when the rest ended.</summary>
    [SerializeOrder(1)]
    public RestMode Mode { get; set; }

    /// <summary>Gets or sets the world tile X of the bed's anchor; <c>0</c> unless sleeping.</summary>
    [SerializeOrder(2)]
    public int BedTileX { get; set; }

    /// <summary>Gets or sets the world tile Y of the bed's anchor; <c>0</c> unless sleeping.</summary>
    [SerializeOrder(3)]
    public int BedTileY { get; set; }
}
