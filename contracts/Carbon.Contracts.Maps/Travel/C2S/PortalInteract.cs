// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Maps.Travel.C2S;

/// <summary>
/// Client requests boarding a world portal or Skyhaven balloon dock to transfer to <see cref="TargetWorldId"/> (ADR-050).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class PortalInteract : PacketBase<PortalInteract>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => MapOpCode.PortalInteract;

    /// <summary>Destination world identifier (e.g. <c>"overworld"</c> or <c>"skyhaven"</c>).</summary>
    [SerializeOrder(0)]
    public string TargetWorldId { get; set; } = string.Empty;

    /// <summary>Portal tile X coordinate in the player's current world.</summary>
    [SerializeOrder(1)]
    public int PortalTileX { get; set; }

    /// <summary>Portal tile Y coordinate in the player's current world.</summary>
    [SerializeOrder(2)]
    public int PortalTileY { get; set; }
}
