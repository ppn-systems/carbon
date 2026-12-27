// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Forge.C2S;

/// <summary>
/// Client sets a gem into a socket of an item at a forge (ADR-093, ADR-099). Answered with a <c>MutationResult</c>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class SetGem : PacketBase<SetGem>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.SetGem;

    /// <summary>Slot of the item, bag or worn.</summary>
    [SerializeOrder(0)]
    public ushort SlotIndex { get; set; }

    /// <summary>The socket.</summary>
    [SerializeOrder(1)]
    public byte SocketIndex { get; set; }

    /// <summary>Bag slot of the gem.</summary>
    [SerializeOrder(2)]
    public ushort GemSlotIndex { get; set; }
}
