// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Pets.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Entities.Pets.C2S;

/// <summary>
/// A player asks for something with one of their pets (ADR-104). Answered by a <see cref="PetsChangedEvent"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class PetCommand : PacketBase<PetCommand>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => EntityOpCode.PetCommand;

    /// <summary>What to do.</summary>
    [SerializeOrder(0)]
    public PetAction Action { get; set; }

    /// <summary>The stable slot, 0 to 5; ignored by <see cref="PetAction.Dismiss"/>.</summary>
    [SerializeOrder(1)]
    public byte Slot { get; set; }

    /// <summary>The bag slot holding the food of <see cref="PetAction.Feed"/>.</summary>
    [SerializeOrder(2)]
    public byte BagSlot { get; set; }
}
