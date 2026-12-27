// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Storage.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Storage.C2S;

/// <summary>
/// Client starts watching what the chests in reach hold when its crafting or build window opens, and stops when it
/// closes (ADR-123). The server answers with <see cref="NearbyStorage"/> now and whenever the totals change.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class StorageWatchRequest : PacketBase<StorageWatchRequest>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.StorageWatch;

    /// <summary>The window that is open; <see cref="StorageWatchPurpose.None"/> to stop.</summary>
    [SerializeOrder(0)]
    public StorageWatchPurpose Purpose { get; set; }
}
