// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Pets.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Entities.Pets.C2S;

/// <summary>
/// Makes the pet of a stable slot follow (ADR-104). The server answers with a <see cref="PetsChangedEvent"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class SummonPet : PacketBase<SummonPet>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => EntityOpCode.SummonPet;

    /// <summary>The stable slot, 0 to 5.</summary>
    [SerializeOrder(0)]
    public byte Slot { get; set; }
}
