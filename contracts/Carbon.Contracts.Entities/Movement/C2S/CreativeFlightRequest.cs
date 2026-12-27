// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Entities.Movement.C2S;

/// <summary>
/// Client request to enable or disable Creative Mode flight and terrain/entity no-clip (ADR-078).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class CreativeFlightRequest : PacketBase<CreativeFlightRequest>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => EntityOpCode.CreativeFlightRequest;

    /// <summary>Whether Creative flight / no-clip should be active.</summary>
    [SerializeOrder(0)]
    public bool IsFlying { get; set; }
}
