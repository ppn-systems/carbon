// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Pets.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Entities.Pets.C2S;

/// <summary>
/// Releases the pet of a stable slot for good (ADR-104). The server answers with a <see cref="PetsChangedEvent"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ReleasePet : PacketBase<ReleasePet>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => EntityOpCode.ReleasePet;

    /// <summary>The stable slot, 0 to 5.</summary>
    [SerializeOrder(0)]
    public byte Slot { get; set; }
}
