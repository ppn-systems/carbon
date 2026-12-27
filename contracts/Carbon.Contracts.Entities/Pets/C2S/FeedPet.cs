// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Pets.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Entities.Pets.C2S;

/// <summary>
/// Feeds the pet of a stable slot one food item (ADR-104). The server answers with a <see cref="PetsChangedEvent"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class FeedPet : PacketBase<FeedPet>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => EntityOpCode.FeedPet;

    /// <summary>The stable slot, 0 to 5.</summary>
    [SerializeOrder(0)]
    public byte Slot { get; set; }

    /// <summary>The bag slot holding the food.</summary>
    [SerializeOrder(1)]
    public byte BagSlot { get; set; }
}
