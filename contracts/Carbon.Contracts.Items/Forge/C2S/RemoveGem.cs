// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Forge.C2S;

/// <summary>
/// Client takes the gem out of a socket at a forge (ADR-093, ADR-099). Answered with a <c>MutationResult</c>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class RemoveGem : PacketBase<RemoveGem>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.RemoveGem;

    /// <summary>Slot of the item, bag or worn.</summary>
    [SerializeOrder(0)]
    public ushort SlotIndex { get; set; }

    /// <summary>The socket.</summary>
    [SerializeOrder(1)]
    public byte SocketIndex { get; set; }
}
