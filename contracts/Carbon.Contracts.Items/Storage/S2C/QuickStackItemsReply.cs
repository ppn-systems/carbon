// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Storage.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Storage.S2C;

/// <summary>
/// The outcome of <see cref="QuickStackItems"/> (ADR-123).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class QuickStackItemsReply : PacketBase<QuickStackItemsReply>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.QuickStackItemsReply;

    /// <summary>Items moved into chests; 0 when nothing could be moved.</summary>
    [SerializeOrder(0)]
    public int Moved { get; set; }
}
