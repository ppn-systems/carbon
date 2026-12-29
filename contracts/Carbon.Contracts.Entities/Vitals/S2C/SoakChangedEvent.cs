// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Entities.Vitals.S2C;

/// <summary>
/// The count of the local player's soak in a hot spring (ADR-213 D3). Sent to that player alone when it starts and when
/// it ends, broken off or done. Nothing answers it.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class SoakChangedEvent : PacketBase<SoakChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => EntityOpCode.SoakChangedEvent;

    /// <summary>Gets or sets how long the player has to stand still from now; <c>0</c> when the count ended.</summary>
    [SerializeOrder(0)]
    public uint Milliseconds { get; set; }
}
