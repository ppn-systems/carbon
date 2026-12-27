// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Common.Wire;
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
public sealed partial class UsePortal : PacketBase<UsePortal>, IPacketStaticOpcode, IPacketValidatable
{
    /// <summary>Longest world id.</summary>
    public const int MaxTargetWorldId = 64;

    /// <inheritdoc/>
    public static ushort StaticOpCode => MapOpCode.UsePortal;

    /// <summary>Destination world identifier (e.g. <c>"overworld"</c> or <c>"skyhaven"</c>).</summary>
    [SerializeOrder(0)]
    public string TargetWorldId { get; set; } = string.Empty;

    /// <summary>Portal tile X coordinate in the player's current world.</summary>
    [SerializeOrder(1)]
    public int PortalTileX { get; set; }

    /// <summary>Portal tile Y coordinate in the player's current world.</summary>
    [SerializeOrder(2)]
    public int PortalTileY { get; set; }

    /// <inheritdoc/>
    public bool Validate([NotNullWhen(false)] out string? failureReason)
    {
        bool fits = WireBounds.Text(this.TargetWorldId, MaxTargetWorldId, MaxTargetWorldId);
        failureReason = fits ? null : "UsePortal is out of its bounds.";
        return fits;
    }
}
