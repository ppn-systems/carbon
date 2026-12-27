// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Maps.Travel.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Maps.Travel.C2S;

/// <summary>
/// The client renames the waystone used (ADR-126 D6). Answered with one <see cref="ListWaystonesReply"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class RenameWaystone : PacketBase<RenameWaystone>, IPacketStaticOpcode, IPacketValidatable
{
    /// <summary>Longest waystone name.</summary>
    public const int MaxName = WaystoneLimits.MaxNameLength;

    /// <inheritdoc/>
    public static ushort StaticOpCode => MapOpCode.RenameWaystone;

    /// <summary>Tile X of the waystone used.</summary>
    [SerializeOrder(0)]
    public int TileX { get; set; }

    /// <summary>Tile Y of the waystone used.</summary>
    [SerializeOrder(1)]
    public int TileY { get; set; }

    /// <summary>The new name; empty clears it.</summary>
    [SerializeOrder(2)]
    public string Name { get; set; } = string.Empty;

    /// <inheritdoc/>
    public bool Validate([NotNullWhen(false)] out string? failureReason)
    {
        bool fits = WireBounds.Text(this.Name, MaxName);
        failureReason = fits ? null : "RenameWaystone is out of its bounds.";
        return fits;
    }
}
