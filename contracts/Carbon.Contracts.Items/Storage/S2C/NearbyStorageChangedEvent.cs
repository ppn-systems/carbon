// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Storage.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Storage.S2C;

/// <summary>
/// The plain items the chests in reach of the player hold, summed per item (ADR-123). Sent to a player watching with
/// <see cref="WatchStorage"/>, at most twice a second.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class NearbyStorageChangedEvent : PacketBase<NearbyStorageChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.NearbyStorageChangedEvent;

    /// <summary>Item id per entry.</summary>
    [SerializeOrder(0)]
    public ushort[] ItemIds { get; set; } = [];

    /// <summary>Total quantity per entry.</summary>
    [SerializeOrder(1)]
    public int[] Totals { get; set; } = [];
}
