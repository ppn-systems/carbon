// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Entities.Presence.S2C;

/// <summary>
/// Pushed to a client when a previously visible entity exits its Area of Interest or despawns.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class EntityLeftViewEvent : PacketBase<EntityLeftViewEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => EntityOpCode.EntityLeftViewEvent;

    /// <summary>Network entity identifier that disappeared.</summary>
    [SerializeOrder(0)]
    public ulong NetworkId { get; set; }
}
